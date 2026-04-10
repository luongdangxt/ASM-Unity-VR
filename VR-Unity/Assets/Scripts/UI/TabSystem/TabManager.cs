using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace AppUI
{
    /// <summary>
    /// Quản lý hệ thống tab UI chính của ứng dụng.
    /// 
    /// Chịu trách nhiệm:
    /// - Chuyển đổi giữa các tab (bật/tắt panel tương ứng)
    /// - Quản lý trạng thái visual của các tab button
    /// - Hỗ trợ chuyển tab bằng code (cho hand gesture)
    /// - Phát event khi tab thay đổi
    /// 
    /// Cấu trúc trong Hierarchy:
    /// MainCanvas
    /// ├── TabBar
    /// │   ├── TabButton_Function  (gắn TabButton.cs)
    /// │   ├── TabButton_Info      (gắn TabButton.cs)
    /// │   ├── TabButton_Results   (gắn TabButton.cs)
    /// │   └── TabButton_Settings  (gắn TabButton.cs)
    /// └── TabContent
    ///     ├── Panel_Function
    ///     ├── Panel_Info
    ///     ├── Panel_Results
    ///     └── Panel_Settings
    /// </summary>
    public class TabManager : MonoBehaviour
    {
        [Header("Tab Buttons")]
        [Tooltip("Danh sách các TabButton theo thứ tự: Chức năng, Thông tin, Kết quả, Cài đặt")]
        [SerializeField] private List<TabButton> tabButtons = new List<TabButton>();

        [Header("Tab Panels")]
        [Tooltip("Danh sách các Panel tương ứng với mỗi tab (cùng thứ tự với tabButtons)")]
        [SerializeField] private List<GameObject> tabPanels = new List<GameObject>();

        [Header("Settings")]
        [Tooltip("Tab mặc định khi khởi động (0-indexed)")]
        [SerializeField] private int defaultTabIndex = 0;

        [Header("Events")]
        [Tooltip("Event được gọi khi tab thay đổi, truyền index của tab mới")]
        public UnityEvent<int> OnTabChanged;

        /// <summary>
        /// Tab đang active hiện tại (0-indexed)
        /// </summary>
        public int CurrentTabIndex { get; private set; } = -1;

        /// <summary>
        /// Enum hỗ trợ chuyển tab bằng tên thay vì index
        /// </summary>
        public enum TabType
        {
            Function = 0,   // Tab Chức năng
            Info = 1,       // Tab Thông tin
            Results = 2,    // Tab Kết quả
            Settings = 3    // Tab Cài đặt
        }

        private void Start()
        {
            // Validate setup
            if (tabButtons.Count != tabPanels.Count)
            {
                Debug.LogError($"[TabManager] Số lượng TabButtons ({tabButtons.Count}) không khớp với TabPanels ({tabPanels.Count})!");
                return;
            }

            if (tabButtons.Count == 0)
            {
                Debug.LogWarning("[TabManager] Chưa có TabButton nào được gán!");
                return;
            }

            // Đăng ký event click cho mỗi tab button
            for (int i = 0; i < tabButtons.Count; i++)
            {
                int tabIndex = i; // Capture for closure
                if (tabButtons[i] != null)
                {
                    tabButtons[i].OnTabClicked += () => SwitchToTab(tabIndex);
                }
            }

            // Chuyển tới tab mặc định
            SwitchToTab(defaultTabIndex);
        }

        /// <summary>
        /// Chuyển sang tab theo index (0-indexed).
        /// Được gọi từ TabButton click hoặc từ hand gesture.
        /// </summary>
        /// <param name="tabIndex">Index của tab cần chuyển tới (0 = Chức năng, 1 = Thông tin, ...)</param>
        public void SwitchToTab(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= tabPanels.Count)
            {
                Debug.LogWarning($"[TabManager] Tab index {tabIndex} không hợp lệ! (Có {tabPanels.Count} tabs)");
                return;
            }

            // Nếu đang ở tab đó rồi thì không làm gì
            if (tabIndex == CurrentTabIndex) return;

            // Tắt tất cả panels và reset tất cả buttons
            for (int i = 0; i < tabPanels.Count; i++)
            {
                if (tabPanels[i] != null)
                    tabPanels[i].SetActive(false);

                if (i < tabButtons.Count && tabButtons[i] != null)
                    tabButtons[i].SetSelected(false);
            }

            // Bật panel và highlight button được chọn
            if (tabPanels[tabIndex] != null)
                tabPanels[tabIndex].SetActive(true);

            if (tabButtons[tabIndex] != null)
                tabButtons[tabIndex].SetSelected(true);

            CurrentTabIndex = tabIndex;

            // Phát event
            OnTabChanged?.Invoke(tabIndex);

            Debug.Log($"[TabManager] Đã chuyển sang tab {tabIndex}: {GetTabName(tabIndex)}");
        }

        /// <summary>
        /// Chuyển tab bằng enum TabType (dễ đọc hơn index).
        /// Ví dụ: SwitchToTab(TabType.Results)
        /// </summary>
        public void SwitchToTab(TabType tabType)
        {
            SwitchToTab((int)tabType);
        }

        /// <summary>
        /// Chuyển sang tab tiếp theo (wrap around).
        /// Hữu ích cho navigation gesture.
        /// </summary>
        public void NextTab()
        {
            int nextIndex = (CurrentTabIndex + 1) % tabPanels.Count;
            SwitchToTab(nextIndex);
        }

        /// <summary>
        /// Chuyển về tab trước đó (wrap around).
        /// </summary>
        public void PreviousTab()
        {
            int prevIndex = CurrentTabIndex - 1;
            if (prevIndex < 0) prevIndex = tabPanels.Count - 1;
            SwitchToTab(prevIndex);
        }

        /// <summary>
        /// Lấy tên tab theo index
        /// </summary>
        private string GetTabName(int index)
        {
            switch (index)
            {
                case 0: return "Chức năng";
                case 1: return "Thông tin";
                case 2: return "Kết quả";
                case 3: return "Cài đặt";
                default: return $"Tab {index}";
            }
        }

        /// <summary>
        /// API public để lấy tên tab hiện tại
        /// </summary>
        public string GetCurrentTabName()
        {
            return GetTabName(CurrentTabIndex);
        }

#if UNITY_EDITOR
        /// <summary>
        /// Context menu để test nhanh trong Editor
        /// </summary>
        [ContextMenu("Test: Switch to Tab 0")]
        private void TestTab0() => SwitchToTab(0);

        [ContextMenu("Test: Switch to Tab 1")]
        private void TestTab1() => SwitchToTab(1);

        [ContextMenu("Test: Switch to Tab 2")]
        private void TestTab2() => SwitchToTab(2);

        [ContextMenu("Test: Switch to Tab 3")]
        private void TestTab3() => SwitchToTab(3);
#endif
    }
}
