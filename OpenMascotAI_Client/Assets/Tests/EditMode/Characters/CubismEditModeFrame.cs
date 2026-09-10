using System.Reflection;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// SDK 5-r.4부터 CubismModel.Update(프레임 시작, 코어 값 동기화 직후)는 에디터 비플레이(UNITY_EDITOR &amp;&amp; !Application.isPlaying)에서
    /// ParameterStore.RestoreParameters()를 건너뛴다(인스펙터에서 만진 값이 매 프레임 되돌아가지 않게).
    /// 플레이어 빌드·플레이 모드는 5-r.3과 같다. EditMode 테스트는 플레이어 프레임을 흉내 내므로
    /// Update 직후 그 복원을 직접 수행한다 — 저장소를 못 잡은 경우(SDK 함정, CharacterLoader 주석)는 그대로 실패시킨다.
    /// </summary>
    static class CubismEditModeFrame
    {
        static readonly FieldInfo StoreField =
            typeof(CubismModel).GetField("_parameterStore", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>플레이어의 CubismModel.Update 후반부(기준선 복원)를 재현한다.</summary>
        public static void RestoreLikePlayer(CubismModel model)
        {
            Assert.IsNotNull(StoreField, "SDK 필드명 변경? CubismModel._parameterStore");
            var store = StoreField.GetValue(model) as CubismParameterStore;
            Assert.IsNotNull(store, "CubismModel이 ParameterStore를 잡지 못함 → 기준선 복원 없음(눈 감김/포화 원인)");
            store.RestoreParameters();
        }
    }
}
