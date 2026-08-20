// LuciaToastListener.cpp
// UserNotificationListener(WinRT)를 감싸 유니티(Mono)가 P/Invoke로 쓸 수 있게 하는 래퍼.
// 워커 스레드가 1초 간격으로 새 토스트를 수집해 내부 큐에 쌓고,
// 호출자는 LTL_Poll로 UTF-8 직렬화된 레코드(\x1E 구분, 필드는 \x1F 구분)를 가져간다.
#include <windows.h>

#include <winrt/base.h>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.UI.Notifications.h>
#include <winrt/Windows.UI.Notifications.Management.h>
#include <winrt/Windows.ApplicationModel.h>

#include <atomic>
#include <mutex>
#include <string>
#include <thread>

using namespace winrt;
using namespace winrt::Windows::UI::Notifications;
using namespace winrt::Windows::UI::Notifications::Management;

namespace
{
    std::thread g_worker;
    std::atomic<bool> g_running{ false };
    // 0=시작 중, 1=동작 중, 2=접근 권한 거부, 3=초기화 오류
    std::atomic<int> g_status{ 0 };
    std::mutex g_queueMutex;
    std::string g_queue; // UTF-8, 레코드 구분자 \x1E, 필드 구분자 \x1F

    std::string ToUtf8(winrt::hstring const& h)
    {
        if (h.empty()) return {};
        int size = ::WideCharToMultiByte(CP_UTF8, 0, h.c_str(), (int)h.size(), nullptr, 0, nullptr, nullptr);
        std::string out(size, 0);
        ::WideCharToMultiByte(CP_UTF8, 0, h.c_str(), (int)h.size(), out.data(), size, nullptr, nullptr);
        return out;
    }

    void WorkerLoop()
    {
        winrt::init_apartment(); // MTA — IAsyncOperation.get() 블로킹 대기가 안전한 아파트먼트
        try
        {
            UserNotificationListener listener = UserNotificationListener::Current();
            auto access = listener.RequestAccessAsync().get();
            if (access != UserNotificationListenerAccessStatus::Allowed)
            {
                g_status = 2;
                return;
            }

            // 기존 exe와 동일한 증분 감지: 시작 시점의 최대 ID를 기준선으로 삼는다
            uint32_t lastId = 0;
            auto initial = listener.GetNotificationsAsync(NotificationKinds::Toast).get();
            for (auto const& n : initial)
                if (n.Id() > lastId) lastId = n.Id();

            g_status = 1;

            while (g_running)
            {
                try
                {
                    auto notifs = listener.GetNotificationsAsync(NotificationKinds::Toast).get();
                    for (auto const& n : notifs)
                    {
                        if (n.Id() <= lastId) continue;
                        lastId = n.Id();

                        std::string app, title, body;
                        try { app = ToUtf8(n.AppInfo().DisplayInfo().DisplayName()); }
                        catch (...) {} // 일부 알림은 AppInfo 조회가 실패할 수 있음
                        try
                        {
                            auto bindings = n.Notification().Visual().Bindings();
                            if (bindings.Size() > 0)
                            {
                                auto texts = bindings.GetAt(0).GetTextElements();
                                for (uint32_t i = 0; i < texts.Size(); ++i)
                                {
                                    std::string t = ToUtf8(texts.GetAt(i).Text());
                                    if (i == 0) title = t;
                                    else
                                    {
                                        if (!body.empty()) body += " ";
                                        body += t;
                                    }
                                }
                            }
                        }
                        catch (...) {}

                        std::string content = body.empty() ? title : (title + " - " + body);
                        if (app.empty() && content.empty()) continue;

                        std::lock_guard<std::mutex> lock(g_queueMutex);
                        if (!g_queue.empty()) g_queue += '\x1E';
                        g_queue += app;
                        g_queue += '\x1F';
                        g_queue += content;
                    }
                }
                catch (...) { /* 일시적 WinRT 오류 — 루프 유지 */ }

                for (int i = 0; i < 10 && g_running; ++i) ::Sleep(100);
            }
        }
        catch (...)
        {
            g_status = 3;
        }
    }
}

extern "C"
{
    __declspec(dllexport) void LTL_Start()
    {
        if (g_running) return;
        g_running = true;
        g_status = 0;
        g_worker = std::thread(WorkerLoop);
    }

    __declspec(dllexport) int LTL_GetStatus()
    {
        return g_status;
    }

    // 대기 중인 레코드를 buf에 UTF-8로 복사하고 쓴 바이트 수를 반환한다 (0 = 없음).
    // 큐 전체가 버퍼에 들어가지 않는 비정상 상황(호출자는 64KB 사용, 사실상 도달 불가)이면
    // 레코드가 잘려 나가는 것을 막기 위해 큐를 버리고 0을 반환한다.
    __declspec(dllexport) int LTL_Poll(char* buf, int bufSize)
    {
        if (!buf || bufSize <= 1) return 0;
        std::lock_guard<std::mutex> lock(g_queueMutex);
        if (g_queue.empty()) return 0;

        int n = (int)g_queue.size();
        if (n + 1 > bufSize)
        {
            g_queue.clear();
            return 0;
        }
        memcpy(buf, g_queue.data(), n);
        buf[n] = 0;
        g_queue.clear();
        return n;
    }

    __declspec(dllexport) void LTL_Stop()
    {
        if (!g_running) return;
        g_running = false;
        if (g_worker.joinable()) g_worker.join();
        g_status = 0;
    }
}
