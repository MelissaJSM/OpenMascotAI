// OmaDComp — DirectComposition 투명 창 스파이크(2026-09-10 투명화 검토 후속).
//
// 무엇을 증명하나: Unity가 알파 포함 RenderTexture에 그린 캐릭터를, Unity 창과 별개의 최상위 창에
// DXGI 플립 모델 컴포지션 스왑체인(DXGI_ALPHA_MODE_PREMULTIPLIED) + DirectComposition 비주얼로 띄울 수 있는가.
// 현재 방식(DwmExtendFrameIntoClientArea + BitBlt 스왑체인)과 달리 플립 모델·정확한 premultiplied 알파·리디렉션 서피스 없음.
//
// 스레드 규약:
//   - 창·DComp 객체는 전용 스레드(WindowThread)가 만들고 메시지 루프를 돈다(DComp 객체는 단일 스레드 사용 전제).
//   - Unity 렌더 스레드는 렌더 이벤트(OnRenderEvent)에서 백버퍼 CopyResource + Present만 한다(DXGI 스왑체인은 스레드 안전).
//   - Unity 메인 스레드는 Create/SetSource/Destroy/GetStats만 부른다.
// 입력 라우팅·히트 테스트는 스파이크 범위 밖(창은 WS_EX_TRANSPARENT로 전부 클릭 투과).
#include <windows.h>
#include <d3d11.h>
#include <dxgi1_3.h>
#include <dcomp.h>
#include <atomic>
#include <cstdio>
#include "IUnityInterface.h"
#include "IUnityGraphics.h"
#include "IUnityGraphicsD3D11.h"

#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "dxgi.lib")
#pragma comment(lib, "dcomp.lib")
#pragma comment(lib, "user32.lib")

namespace {

template <class T> void SafeRelease(T*& p) { if (p) { p->Release(); p = nullptr; } }

IUnityInterfaces* g_unity = nullptr;
IUnityGraphics* g_gfx = nullptr;
ID3D11Device* g_device = nullptr;              // Unity 소유(Release 금지)

HWND g_hwnd = nullptr;
HANDLE g_thread = nullptr;
DWORD g_threadId = 0;
HANDLE g_readyEvent = nullptr;
int g_x = 0, g_y = 0, g_w = 0, g_h = 0;

IDXGISwapChain1* g_swap = nullptr;
IDCompositionDevice* g_dcomp = nullptr;
IDCompositionTarget* g_target = nullptr;
IDCompositionVisual* g_visual = nullptr;
ID3D11DeviceContext* g_ctx = nullptr;

std::atomic<ID3D11Texture2D*> g_src{ nullptr };   // Unity RenderTexture 네이티브 텍스처(Unity 소유)
std::atomic<long> g_presented{ 0 };
std::atomic<long> g_lastHr{ 0 };
std::atomic<long> g_createHr{ 0 };
std::atomic<int> g_srcMismatch{ 0 };
char g_lastError[256] = "";

void SetError(const char* what, HRESULT hr) { _snprintf_s(g_lastError, _TRUNCATE, "%s hr=0x%08lX", what, (unsigned long)hr); }

LRESULT CALLBACK WndProc(HWND h, UINT m, WPARAM w, LPARAM l)
{
    switch (m)
    {
    case WM_NCHITTEST: return HTTRANSPARENT;   // 스파이크: 전부 클릭 투과(WS_EX_TRANSPARENT와 이중 보험)
    case WM_DESTROY: PostQuitMessage(0); return 0;
    }
    return DefWindowProcW(h, m, w, l);
}

HRESULT CreateCompositionChain()
{
    IDXGIDevice* dxgiDev = nullptr; IDXGIAdapter* adapter = nullptr; IDXGIFactory2* factory = nullptr;
    HRESULT hr = g_device->QueryInterface(__uuidof(IDXGIDevice), (void**)&dxgiDev);
    if (FAILED(hr)) { SetError("QueryInterface(IDXGIDevice)", hr); return hr; }
    hr = dxgiDev->GetAdapter(&adapter);
    if (FAILED(hr)) { SetError("GetAdapter", hr); SafeRelease(dxgiDev); return hr; }
    hr = adapter->GetParent(__uuidof(IDXGIFactory2), (void**)&factory);
    if (FAILED(hr)) { SetError("GetParent(IDXGIFactory2)", hr); SafeRelease(adapter); SafeRelease(dxgiDev); return hr; }

    DXGI_SWAP_CHAIN_DESC1 d = {};
    d.Width = g_w; d.Height = g_h;
    d.Format = DXGI_FORMAT_R8G8B8A8_UNORM;          // Unity ARGB32 RT(R8G8B8A8_UNORM[_SRGB])와 같은 타입 그룹 → CopyResource 가능
    d.SampleDesc.Count = 1;
    d.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    d.BufferCount = 2;
    d.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
    d.AlphaMode = DXGI_ALPHA_MODE_PREMULTIPLIED;    // HWND 스왑체인엔 없는 옵션 — 컴포지션 스왑체인이라 가능
    d.Scaling = DXGI_SCALING_STRETCH;
    hr = factory->CreateSwapChainForComposition(dxgiDev, &d, nullptr, &g_swap);
    if (FAILED(hr)) SetError("CreateSwapChainForComposition", hr);

    if (SUCCEEDED(hr))
    {
        hr = DCompositionCreateDevice(dxgiDev, __uuidof(IDCompositionDevice), (void**)&g_dcomp);
        if (FAILED(hr)) SetError("DCompositionCreateDevice", hr);
    }
    if (SUCCEEDED(hr)) { hr = g_dcomp->CreateTargetForHwnd(g_hwnd, TRUE, &g_target); if (FAILED(hr)) SetError("CreateTargetForHwnd", hr); }
    if (SUCCEEDED(hr)) { hr = g_dcomp->CreateVisual(&g_visual); if (FAILED(hr)) SetError("CreateVisual", hr); }
    if (SUCCEEDED(hr)) { hr = g_visual->SetContent(g_swap); if (FAILED(hr)) SetError("SetContent", hr); }
    if (SUCCEEDED(hr)) { hr = g_target->SetRoot(g_visual); if (FAILED(hr)) SetError("SetRoot", hr); }
    if (SUCCEEDED(hr)) { hr = g_dcomp->Commit(); if (FAILED(hr)) SetError("Commit", hr); }

    SafeRelease(factory); SafeRelease(adapter); SafeRelease(dxgiDev);
    return hr;
}

DWORD WINAPI WindowThread(LPVOID)
{
    WNDCLASSW wc = {};
    wc.lpfnWndProc = WndProc;
    wc.hInstance = GetModuleHandleW(nullptr);
    wc.lpszClassName = L"OmaDCompSpikeWindow";
    wc.hCursor = LoadCursorW(nullptr, (LPCWSTR)IDC_ARROW);
    RegisterClassW(&wc);

    // NOREDIRECTIONBITMAP: GDI 리디렉션 서피스 없음(DComp가 창 내용 전부) / TOPMOST / TOOLWINDOW(작업표시줄·Alt+Tab 숨김)
    // LAYERED+TRANSPARENT: 히트 테스트 전부 투과(스파이크). NOACTIVATE: 포커스를 빼앗지 않는다.
    DWORD ex = WS_EX_NOREDIRECTIONBITMAP | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
    g_hwnd = CreateWindowExW(ex, wc.lpszClassName, L"OpenMascotAI DComp Spike", WS_POPUP,
                             g_x, g_y, g_w, g_h, nullptr, nullptr, wc.hInstance, nullptr);
    HRESULT hr = g_hwnd ? S_OK : HRESULT_FROM_WIN32(GetLastError());
    if (!g_hwnd) SetError("CreateWindowExW", hr);
    if (SUCCEEDED(hr)) hr = CreateCompositionChain();
    g_createHr.store((long)hr);
    if (SUCCEEDED(hr)) ShowWindow(g_hwnd, SW_SHOWNOACTIVATE);
    SetEvent(g_readyEvent);
    if (FAILED(hr)) { if (g_hwnd) { DestroyWindow(g_hwnd); g_hwnd = nullptr; } return 1; }

    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) { TranslateMessage(&msg); DispatchMessageW(&msg); }

    // 창 스레드에서 만든 DComp 객체는 여기서 해제
    SafeRelease(g_visual); SafeRelease(g_target); SafeRelease(g_dcomp); SafeRelease(g_swap);
    g_hwnd = nullptr;
    return 0;
}

void UNITY_INTERFACE_API OnDeviceEvent(UnityGfxDeviceEventType type)
{
    if (type == kUnityGfxDeviceEventInitialize)
    {
        if (g_gfx && g_gfx->GetRenderer() == kUnityGfxRendererD3D11)
        {
            auto* d3d = g_unity->Get<IUnityGraphicsD3D11>();
            g_device = d3d ? d3d->GetDevice() : nullptr;
            if (g_device) g_device->GetImmediateContext(&g_ctx);
        }
    }
    else if (type == kUnityGfxDeviceEventShutdown)
    {
        SafeRelease(g_ctx);
        g_device = nullptr;
    }
}

void UNITY_INTERFACE_API OnRenderEvent(int /*eventId*/)
{
    ID3D11Texture2D* src = g_src.load();
    if (!g_swap || !g_ctx || !src || g_createHr.load() != 0) return;

    ID3D11Texture2D* back = nullptr;
    HRESULT hr = g_swap->GetBuffer(0, __uuidof(ID3D11Texture2D), (void**)&back);
    if (FAILED(hr)) { g_lastHr.store((long)hr); return; }

    D3D11_TEXTURE2D_DESC sd, bd; src->GetDesc(&sd); back->GetDesc(&bd);
    if (sd.Width != bd.Width || sd.Height != bd.Height || sd.SampleDesc.Count != 1)
    {
        g_srcMismatch.store(1); back->Release(); return;   // CopyResource 전제(같은 크기·비MSAA) 위반 — 통계로 알린다
    }
    g_ctx->CopyResource(back, src);
    back->Release();
    hr = g_swap->Present(1, 0);   // 플립 모델: vblank 동기(60Hz 상한). 지연 큐가 차면 여기서 렌더 스레드가 대기한다.
    g_lastHr.store((long)hr);
    if (SUCCEEDED(hr)) g_presented.fetch_add(1);
}

} // namespace

extern "C" {

UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* unity)
{
    g_unity = unity;
    g_gfx = unity->Get<IUnityGraphics>();
    g_gfx->RegisterDeviceEventCallback(OnDeviceEvent);
    OnDeviceEvent(kUnityGfxDeviceEventInitialize);   // 플러그인이 늦게 로드되면 Initialize 이벤트를 놓친다 — 관례대로 직접 호출
}

UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API UnityPluginUnload()
{
    if (g_gfx) g_gfx->UnregisterDeviceEventCallback(OnDeviceEvent);
    g_gfx = nullptr; g_unity = nullptr;
}

/// 창 + 컴포지션 스왑체인 + DComp 비주얼을 만든다. 반환 = HRESULT(0 = 성공). 이미 있으면 그대로 0.
UNITY_INTERFACE_EXPORT int UNITY_INTERFACE_API OmaDComp_Create(int x, int y, int w, int h)
{
    if (g_thread) return 0;
    if (!g_device) { SetError("D3D11 device 없음(플러그인 로드 전이거나 D3D11 아님)", E_FAIL); return (int)E_FAIL; }
    g_x = x; g_y = y; g_w = w; g_h = h;
    g_presented.store(0); g_lastHr.store(0); g_createHr.store(0); g_srcMismatch.store(0); g_lastError[0] = 0;
    g_readyEvent = CreateEventW(nullptr, TRUE, FALSE, nullptr);
    g_thread = CreateThread(nullptr, 0, WindowThread, nullptr, 0, &g_threadId);
    if (!g_thread) { SetError("CreateThread", HRESULT_FROM_WIN32(GetLastError())); return (int)E_FAIL; }
    WaitForSingleObject(g_readyEvent, 5000);
    CloseHandle(g_readyEvent); g_readyEvent = nullptr;
    long hr = g_createHr.load();
    if (hr != 0) { WaitForSingleObject(g_thread, 2000); CloseHandle(g_thread); g_thread = nullptr; }
    return (int)hr;
}

/// Unity RenderTexture.GetNativeTexturePtr() — 스왑체인과 같은 크기·비MSAA·R8G8B8A8 계열이어야 한다.
UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API OmaDComp_SetSource(void* d3d11Texture2D)
{
    g_src.store((ID3D11Texture2D*)d3d11Texture2D);
}

UNITY_INTERFACE_EXPORT UnityRenderingEvent UNITY_INTERFACE_API OmaDComp_GetRenderEventFunc() { return OnRenderEvent; }

UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API OmaDComp_Destroy()
{
    g_src.store(nullptr);
    if (g_hwnd) PostMessageW(g_hwnd, WM_CLOSE, 0, 0);
    if (g_thread) { WaitForSingleObject(g_thread, 3000); CloseHandle(g_thread); g_thread = nullptr; }
}

/// 통계: presented = Present 성공 횟수, lastHr = 마지막 Present/GetBuffer 결과, mismatch = 소스 크기 불일치 감지(1).
UNITY_INTERFACE_EXPORT void UNITY_INTERFACE_API OmaDComp_GetStats(int* presented, int* lastHr, int* mismatch)
{
    if (presented) *presented = (int)g_presented.load();
    if (lastHr) *lastHr = (int)g_lastHr.load();
    if (mismatch) *mismatch = g_srcMismatch.load();
}

/// 마지막 오류 문자열(ASCII). buf에 복사, 반환 = 길이.
UNITY_INTERFACE_EXPORT int UNITY_INTERFACE_API OmaDComp_GetLastError(char* buf, int size)
{
    if (!buf || size <= 0) return 0;
    int n = (int)strlen(g_lastError); if (n >= size) n = size - 1;
    memcpy(buf, g_lastError, n); buf[n] = 0; return n;
}

} // extern "C"
