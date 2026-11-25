using UnityEngine;
using UnityEngine.InputSystem;

namespace Scotoma.Core
{
    /// <summary>
    /// Resources/Input/ScotomaInputRegistry.asset에서 Assets/_Project/Settings/ScotomaControls.inputactions를
    /// 단일 진실 공급원(SSOT)으로 참조하기 위한 경량 레지스트리 ScriptableObject입니다.
    /// </summary>
    public sealed class ScotomaInputAssetRegistry : ScriptableObject
    {
        [SerializeField] private InputActionAsset controlsAsset;

        public InputActionAsset ControlsAsset
        {
            get => controlsAsset;
            set => controlsAsset = value;
        }
    }
}
