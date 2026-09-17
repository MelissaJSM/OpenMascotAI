// ──────────────────────────────────────────────────────────────────────────────
// Editor/CharacterUiBaker.Prefabs.cs — CharacterUiBaker의 행 프리팹 조각(partial).
// 매핑 창 목록이 런타임에 복제하는 MotionRow.prefab(라벨·▶·스위치)과 PartGroupRow.prefab(입력 2·버튼 3·접힌 모션 목록)을
// 씬 템플릿 행에서 조립해 Assets/Prefabs/UiObject/에 저장한다. CharacterUiBaker.Bake ④ 단계에서 호출.
// EN: Partial of CharacterUiBaker that bakes the MotionRow and PartGroupRow prefabs (cloned at runtime by
//     CharacterMappingController) from scene template rows and saves them under Assets/Prefabs/UiObject.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>CharacterUiBaker의 행 프리팹 베이커(MotionRow·PartGroupRow) 부분(partial).</summary>
    public static partial class CharacterUiBaker
    {
        // ── 행 프리팹 ───────────────────────────────────────────────────────
        /// <summary>
        /// MotionRow.prefab 생성 — 토글 행(IsTouchMotion)을 복제해 라벨을 신축·말줄임으로 바꾸고 ▶ 재생 버튼을 스위치 앞에 놓는다.
        /// 행 높이 40은 LayoutElement로 고정(높이 제어형 목록 계약). 씬 임시 오브젝트는 SavePrefab이 지운다.
        /// </summary>
        static void BakeMotionRowPrefab(Transform toggleRow)
        {
            var temp = CloneRow(toggleRow, null, "MotionRow", "motion");
            temp.sizeDelta = new Vector2(398f, 40f);
            var tle = temp.GetComponent<LayoutElement>(); tle.preferredHeight = 40f; tle.minHeight = 40f;   // 리스트 VLG가 이 값으로 행 높이를 정한다
            // 라벨은 설정 행에서 물려받은 고정 290px 사각형(x=16, 좌측 고정)이라 긴 파일명이 ▶ 버튼과 스위치를
            // 그대로 덮었다. 좌 16px에서 우측 여백 120px 앞까지 신축시키고 넘치면 말줄임 처리한다.
            var lbl = temp.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? temp.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                var lrt = (RectTransform)lbl.transform;
                lrt.anchorMin = new Vector2(0f, 0.5f); lrt.anchorMax = new Vector2(1f, 0.5f); lrt.pivot = new Vector2(0f, 0.5f);
                lrt.offsetMin = new Vector2(16f, -20f); lrt.offsetMax = new Vector2(-120f, 20f);
                lbl.enableAutoSizing = false; lbl.fontSize = UiTheme.FontMedium;
                lbl.overflowMode = TextOverflowModes.Ellipsis; lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.alignment = TextAlignmentOptions.MidlineLeft;
            }
            // 스위치가 우측 -16..-72를 쓴다 — ▶는 그 앞(-84), 라벨 끝(-120)과 8px 간격.
            var play = NewButton("Play", temp, "▶", 28f);
            var prt = (RectTransform)play.transform; prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f); prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-84f, 0f); prt.sizeDelta = new Vector2(28f, 24f);
            var ple = play.GetComponent<LayoutElement>(); if (ple != null) Object.DestroyImmediate(ple);
            SavePrefab(temp.gameObject, MotionRowPrefabPath);
        }

        /// <summary>
        /// PartGroupRow.prefab 생성 — 세로 3단(입력 행: 그룹 이름·접두사 / 버튼 행: 고르기·모션…·삭제 / 접힌 MotionList).
        /// 입력칸은 설정 탭 입력 행(inputRow)에서 복제한다. 높이 제어형(CSF 없음)이라 부모 GroupList가 선호 높이로 키운다.
        /// </summary>
        static void BakePartGroupRowPrefab(Transform inputRow)
        {
            var root = NewUi("PartGroupRow", null); root.sizeDelta = new Vector2(398f, 88f);
            var img = root.gameObject.AddComponent<Image>(); img.sprite = s_control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface;
            // 높이 제어형: 부모 GroupList(VLG childControlHeight=true)가 이 VLG의 선호 높이(줄 34+34+접힌 목록)로 행을 키운다 — CSF 없음.
            var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(8, 8, 6, 6); vlg.spacing = 4f;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;
            // 입력 행 템플릿(구 UserName, 현재는 ServerPort)마다 InputObject 이름이 다르게 개명돼 있다(씬 실측) — 이름 대신 컴포넌트로 찾는다.
            var srcInputField = inputRow.GetComponentInChildren<TMP_InputField>(true) ?? throw new Exception("입력 행 템플릿에 TMP_InputField 없음: " + inputRow.name);
            var srcInput = srcInputField.transform;
            // 1행: 입력 2개. 한 줄에 버튼 3개까지 밀어 넣으면 접두사 칸이 60px로 찌그러져 글자가 겹쳤다 → 2줄로 나눈다.
            var line = NewUi("Line", root); line.sizeDelta = new Vector2(0, 34f);
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var hlg = line.gameObject.AddComponent<HorizontalLayoutGroup>(); hlg.spacing = 6f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            CloneInput(srcInput, line, "Name", "그룹 이름", 160f, 0f);
            CloneInput(srcInput, line, "Prefixes", "드로어블 ID 접두사(쉼표 구분)", 120f, 1f);
            // 2행: 버튼 3(폭은 라벨 길이에서 계산 — 손으로 적은 폭이 글자보다 좁아 잘리던 걸 막는다)
            var buttons = NewUi("Buttons", root); buttons.sizeDelta = new Vector2(0, 34f);
            buttons.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            var bhlg = buttons.gameObject.AddComponent<HorizontalLayoutGroup>(); bhlg.spacing = 6f; bhlg.childAlignment = TextAnchor.MiddleLeft;
            bhlg.childControlWidth = true; bhlg.childControlHeight = true; bhlg.childForceExpandWidth = false; bhlg.childForceExpandHeight = false;
            NewButton("Pick", buttons, "캐릭터에서 고르기");
            NewButton("Motions", buttons, "모션…");
            NewButton("Remove", buttons, "삭제");
            // 3행: 접힌 모션 목록(런타임에 MotionRow 채움)
            var list = AddListContainer(root, "MotionList"); list.gameObject.SetActive(false);
            SavePrefab(root.gameObject, PartGroupRowPrefabPath);
        }

        /// <summary>
        /// 설정 탭 입력칸을 복제해 이름·플레이스홀더를 바꾸고 씬 배선을 지운 뒤 매핑 창 글자 크기(MapInputSize)로 맞춘다.
        /// minWidth/flexible은 HLG 안에서의 폭 배분(LayoutElement). 반환은 복제본의 TMP_InputField.
        /// </summary>
        static TMP_InputField CloneInput(Transform srcInputObject, Transform parent, string name, string placeholder, float minWidth, float flexible)
        {
            var go = Object.Instantiate(srcInputObject.gameObject, parent);
            UnpackIfInstanceRoot(go);
            go.name = name;
            var f = go.GetComponent<TMP_InputField>() ?? throw new Exception("TMP_InputField 없음");
            foreach (var c in go.GetComponentsInChildren<Component>(true)) ClearPersistentCalls(c);
            f.SetTextWithoutNotify("");
            // 설정 화면 입력칸(SettingInput)의 글자 크기를 그대로 물려받으면 매핑 창 폭에서 겹치고 잘린다.
            // pointSize 세터는 값이 같으면 아무것도 안 하므로(기본 14) SetGlobalPointSize를 직접 부른다.
            f.pointSize = MapInputSize;
            f.SetGlobalPointSize(MapInputSize);
            if (f.placeholder is TMP_Text ph)   // placeholder는 Graphic — TMP_Text로 좁혀 캐스팅
            { ph.text = placeholder; ph.enableAutoSizing = false; ph.fontSize = MapInputSize; }
            if (f.textComponent != null) { f.textComponent.enableAutoSizing = false; f.textComponent.fontSize = MapInputSize; }
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>(); le.minWidth = minWidth; le.flexibleWidth = flexible; le.preferredHeight = 30f;
            go.SetActive(true);
            return f;
        }

        /// <summary>씬 임시 오브젝트를 프리팹 에셋으로 저장하고 임시 오브젝트를 지운다. 폴더는 없으면 만든다. 저장 실패 시 예외(임시는 이미 삭제됨).</summary>
        static void SavePrefab(GameObject temp, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            PrefabUtility.SaveAsPrefabAsset(temp, path, out bool ok);
            Object.DestroyImmediate(temp);
            if (!ok) throw new Exception("프리팹 저장 실패: " + path);
        }
    }
}
