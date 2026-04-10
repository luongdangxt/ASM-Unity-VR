using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace AppUI
{
    /// <summary>
    /// Component cho mỗi tab button.
    /// Quản lý visual states (normal, selected, hover) và phát event khi click.
    /// 
    /// Gắn script này vào mỗi Button trong TabBar.
    /// 
    /// Cấu trúc GameObject:
    /// TabButton (Button + Image + TabButton.cs)
    /// ├── Icon (Image) — optional
    /// └── Label (TextMeshProUGUI)
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class TabButton : MonoBehaviour
    {
        [Header("Visual Settings")]
        [Tooltip("Màu nền khi tab đang được chọn")]
        [SerializeField] private Color selectedColor = new Color(0.2f, 0.6f, 1f, 1f);

        [Tooltip("Màu nền khi tab không được chọn")]
        [SerializeField] private Color normalColor = new Color(0.15f, 0.15f, 0.2f, 0.9f);

        [Tooltip("Màu text khi tab đang được chọn")]
        [SerializeField] private Color selectedTextColor = Color.white;

        [Tooltip("Màu text khi tab không được chọn")]
        [SerializeField] private Color normalTextColor = new Color(0.6f, 0.6f, 0.7f, 1f);

        [Header("Components")]
        [Tooltip("Text hiển thị tên tab")]
        [SerializeField] private TextMeshProUGUI labelText;

        [Tooltip("Icon của tab (optional)")]
        [SerializeField] private Image iconImage;

        [Tooltip("Indicator bar phía dưới khi tab active (optional)")]
        [SerializeField] private GameObject activeIndicator;

        /// <summary>
        /// Event được gọi khi tab button được click.
        /// TabManager sẽ listen event này.
        /// </summary>
        public event Action OnTabClicked;

        /// <summary>
        /// Tab này đang được chọn hay không
        /// </summary>
        public bool IsSelected { get; private set; }

        private Button button;
        private Image backgroundImage;

        private void Awake()
        {
            button = GetComponent<Button>();
            backgroundImage = GetComponent<Image>();

            // Auto-find label nếu chưa gán
            if (labelText == null)
                labelText = GetComponentInChildren<TextMeshProUGUI>();

            // Đăng ký click event
            button.onClick.AddListener(HandleClick);
        }

        private void OnDestroy()
        {
            if (button != null)
                button.onClick.RemoveListener(HandleClick);
        }

        /// <summary>
        /// Xử lý khi button được click
        /// </summary>
        private void HandleClick()
        {
            OnTabClicked?.Invoke();
        }

        /// <summary>
        /// Cập nhật trạng thái visual selected/deselected.
        /// Được gọi từ TabManager.
        /// </summary>
        /// <param name="selected">True nếu tab được chọn</param>
        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            UpdateVisual();
        }

        /// <summary>
        /// Cập nhật màu sắc và hiển thị dựa trên trạng thái
        /// </summary>
        private void UpdateVisual()
        {
            // Background color
            if (backgroundImage != null)
            {
                backgroundImage.color = IsSelected ? selectedColor : normalColor;
            }

            // Text color
            if (labelText != null)
            {
                labelText.color = IsSelected ? selectedTextColor : normalTextColor;
                labelText.fontStyle = IsSelected ? FontStyles.Bold : FontStyles.Normal;
            }

            // Icon color (nếu có)
            if (iconImage != null)
            {
                iconImage.color = IsSelected ? selectedTextColor : normalTextColor;
            }

            // Active indicator (thanh bar phía dưới)
            if (activeIndicator != null)
            {
                activeIndicator.SetActive(IsSelected);
            }
        }

        /// <summary>
        /// Đặt text cho tab button
        /// </summary>
        public void SetLabel(string text)
        {
            if (labelText != null)
                labelText.text = text;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Tự động setup component trong Editor
        /// </summary>
        [ContextMenu("Auto Setup")]
        private void AutoSetup()
        {
            button = GetComponent<Button>();
            backgroundImage = GetComponent<Image>();
            labelText = GetComponentInChildren<TextMeshProUGUI>();

            if (backgroundImage != null)
            {
                backgroundImage.color = normalColor;
                // Rounded corner effect — dùng sprite nếu có
            }

            // Tạo active indicator nếu chưa có
            if (activeIndicator == null)
            {
                var indicator = new GameObject("ActiveIndicator");
                indicator.transform.SetParent(transform);

                var indicatorImage = indicator.AddComponent<Image>();
                indicatorImage.color = selectedColor;

                var rt = indicator.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0, 0);
                rt.anchorMax = new Vector2(1, 0);
                rt.sizeDelta = new Vector2(0, 3f);
                rt.anchoredPosition = Vector2.zero;

                activeIndicator = indicator;
                indicator.SetActive(false);
            }

            Debug.Log($"[TabButton] Auto setup hoàn tất cho '{gameObject.name}'");
        }
#endif
    }
}
