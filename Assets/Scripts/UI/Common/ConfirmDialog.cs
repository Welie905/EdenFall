using System;
using EdenFall.Core;
using TMPro;
using UnityEngine;

namespace EdenFall.UI
{
    /// <summary>
    /// 通用二次確認彈窗（常駐 Canvas，Title 與暫停選單共用）。也可作為只有一個按鈕的訊息框。
    /// 註冊至 CoreServices，讓 Title 場景的 UI 取得常駐實例。開啟時預設焦點在「取消」。
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class ConfirmDialog : MonoBehaviour
    {
        [SerializeField, Tooltip("訊息文字。")]
        private TMP_Text messageText;

        [SerializeField, Tooltip("確定按鈕。")]
        private UnityEngine.UI.Button confirmButton;

        [SerializeField, Tooltip("確定按鈕文字。")]
        private TMP_Text confirmLabel;

        [SerializeField, Tooltip("取消按鈕。")]
        private UnityEngine.UI.Button cancelButton;

        [SerializeField, Tooltip("取消按鈕文字。")]
        private TMP_Text cancelLabel;

        [SerializeField, Tooltip("預設確定文字。")]
        private string defaultConfirmText = "確定";

        [SerializeField, Tooltip("預設取消文字。")]
        private string defaultCancelText = "取消";

        [SerializeField, Tooltip("訊息模式（單一按鈕）的按鈕文字。")]
        private string acknowledgeText = "好";

        private CanvasGroup _group;
        private Action _onConfirm;
        private Action _onCancel;

        /// <summary>彈窗是否開啟中。</summary>
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            UIVisibility.SetVisible(_group, false);
            if (confirmButton != null) confirmButton.onClick.AddListener(HandleConfirm);
            if (cancelButton != null) cancelButton.onClick.AddListener(Cancel);
            CoreServices.Register(this);
        }

        private void OnDestroy()
        {
            CoreServices.Unregister(this);
        }

        /// <summary>顯示確認彈窗。</summary>
        public void Show(string message, Action onConfirm, Action onCancel = null, string confirmText = null, string cancelText = null)
        {
            Open(message, onConfirm, onCancel, confirmText ?? defaultConfirmText, cancelText ?? defaultCancelText, true);
            UIVisibility.Select(cancelButton);
        }

        /// <summary>顯示只有一個按鈕的訊息框（例：存檔損毀提示）。</summary>
        public void ShowMessage(string message, Action onClose = null)
        {
            Open(message, onClose, null, acknowledgeText, null, false);
            UIVisibility.Select(confirmButton);
        }

        /// <summary>開啟中更新訊息文字（例：倒數秒數）。</summary>
        public void SetMessage(string message)
        {
            if (IsOpen && messageText != null) messageText.text = message;
        }

        /// <summary>取消並關閉（ESC 或取消按鈕）。訊息模式下等同按下唯一按鈕。</summary>
        public void Cancel()
        {
            if (!IsOpen) return;
            bool messageMode = cancelButton == null || !cancelButton.gameObject.activeSelf;
            Action callback = messageMode ? _onConfirm : _onCancel;
            Close();
            callback?.Invoke();
        }

        /// <summary>直接關閉，不呼叫任何回呼（離開暫停等情況清場用）。</summary>
        public void Close()
        {
            IsOpen = false;
            _onConfirm = null;
            _onCancel = null;
            UIVisibility.SetVisible(_group, false);
        }

        private void Open(string message, Action onConfirm, Action onCancel, string confirmText, string cancelText, bool showCancel)
        {
            if (messageText != null) messageText.text = message;
            if (confirmLabel != null) confirmLabel.text = confirmText;
            if (cancelLabel != null && cancelText != null) cancelLabel.text = cancelText;
            if (cancelButton != null) cancelButton.gameObject.SetActive(showCancel);
            _onConfirm = onConfirm;
            _onCancel = onCancel;
            IsOpen = true;
            UIVisibility.SetVisible(_group, true);
            transform.SetAsLastSibling();
        }

        private void HandleConfirm()
        {
            if (!IsOpen) return;
            Action callback = _onConfirm;
            Close();
            callback?.Invoke();
        }
    }
}
