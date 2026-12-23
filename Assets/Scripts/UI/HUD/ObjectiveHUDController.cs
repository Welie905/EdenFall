using EdenFall.Core;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>任務清單（探索 HUD 內）：顯示 <see cref="ObjectiveTracker"/> 的目前目標；沒有目標時隱藏。</summary>
    public sealed class ObjectiveHUDController : MonoBehaviour
    {
        [SerializeField, Tooltip("整個任務清單的顯示根物件（不可是本物件）。")]
        private GameObject root;

        [SerializeField, Tooltip("目前目標文字。")]
        private TMP_Text objectiveText;

        private ObjectiveTracker _tracker;

        private void Start()
        {
            CoreServices.WhenReady(Bind);
        }

        private void OnDestroy()
        {
            if (_tracker != null) _tracker.Changed -= Refresh;
        }

        private void Bind()
        {
            if (this == null) return;
            if (CoreServices.TryGet(out _tracker)) _tracker.Changed += Refresh;
            Refresh();
        }

        private void Refresh()
        {
            ObjectiveStep step = _tracker != null ? _tracker.Current : null;
            root.SetActive(step != null);
            if (step != null) objectiveText.text = step.text;
        }
    }
}