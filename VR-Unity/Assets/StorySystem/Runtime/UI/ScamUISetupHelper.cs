using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DanielLuong.StorySystem.Runtime
{
    /// <summary>
    /// Helper tự động dựng TOÀN BỘ UI hierarchy cho hệ thống giả lập lừa đảo.
    /// Chuột phải vào Component → "Build Scam UI Hierarchy" để chạy.
    /// Tất cả Panel đã bao gồm đầy đủ visual elements: Text, Button, Image, Layout.
    /// </summary>
    public class ScamUISetupHelper : MonoBehaviour
    {
        // ============================================================
        //  DESIGN TOKENS — Thay đổi ở đây để đổi toàn bộ style
        // ============================================================
        private static readonly Color COLOR_PRIMARY = new Color(0.12f, 0.56f, 0.95f);      // Xanh dương chủ đạo
        private static readonly Color COLOR_DANGER = new Color(0.89f, 0.22f, 0.21f);        // Đỏ nguy hiểm
        private static readonly Color COLOR_SUCCESS = new Color(0.11f, 0.69f, 0.38f);       // Xanh lá xác nhận
        private static readonly Color COLOR_DARK_BG = new Color(0.10f, 0.10f, 0.12f, 0.95f); // Nền tối
        private static readonly Color COLOR_CARD_BG = new Color(0.16f, 0.17f, 0.20f);       // Card
        private static readonly Color COLOR_TEXT_PRIMARY = Color.white;
        private static readonly Color COLOR_TEXT_SECONDARY = new Color(0.65f, 0.65f, 0.70f);
        private static readonly Color COLOR_TEXT_MUTED = new Color(0.45f, 0.45f, 0.50f);
        private static readonly Color COLOR_INPUT_BG = new Color(0.22f, 0.23f, 0.26f);
        private static readonly Color COLOR_OVERLAY = new Color(0f, 0f, 0f, 0.85f);

        private const float FONT_SIZE_TITLE = 28f;
        private const float FONT_SIZE_BODY = 20f;
        private const float FONT_SIZE_SMALL = 16f;
        private const float FONT_SIZE_LABEL = 14f;
        private const float CORNER_RADIUS = 12f;

        // ============================================================
        //  MAIN ENTRY POINT
        // ============================================================

        [ContextMenu("Build Scam UI Hierarchy")]
        public void BuildHierarchy()
        {
            Debug.Log("[ScamUISetupHelper] 🔧 Bắt đầu xây dựng toàn bộ Scam UI...");

            // Canvas chính
            GameObject canvasGo = FindOrCreateCanvas("ScamUICanvas", 500);
            Transform root = canvasGo.transform;

            // 0. Phone Message UI (Chat Panel)
            BuildPhoneMessageUI(root);

            // 1-4. Các Panel lừa đảo chức năng
            FakeBankTransferUI bankUI = BuildBankTransferPanel(root);
            FakeOTPInputUI otpUI = BuildOTPPanel(root);
            FakeCameraUI cameraUI = BuildCameraPanel(root);
            FakeWebBrowserUI browserUI = BuildBrowserPanel(root);

            // Gắn ScamUIManager
            ScamUIManager manager = gameObject.GetComponent<ScamUIManager>();
            if (manager == null) manager = gameObject.AddComponent<ScamUIManager>();
            manager.bankUI = bankUI;
            manager.otpUI = otpUI;
            manager.cameraUI = cameraUI;
            manager.browserUI = browserUI;

            Debug.Log("[ScamUISetupHelper] ✅ Hoàn tất! Phone Chat + 4 Panel lừa đảo đã được dựng xong.");
        }

        // ============================================================
        //  1. BANK TRANSFER PANEL
        // ============================================================

        private FakeBankTransferUI BuildBankTransferPanel(Transform root)
        {
            // --- Panel gốc ---
            GameObject panel = CreateFullscreenPanel("BankTransferPanel", root, COLOR_DARK_BG);

            // --- Nội dung căn giữa (Card) ---
            GameObject card = CreateCard("BankCard", panel.transform, 460f, 620f);
            var cardLayout = card.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(cardLayout, 20f, new RectOffset(28, 28, 24, 24));

            // --- Header ---
            GameObject header = CreateLayoutChild("Header", card.transform, 0, 50);
            var headerLayout = header.AddComponent<HorizontalLayoutGroup>();
            headerLayout.spacing = 12f;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.childControlWidth = false;
            headerLayout.childControlHeight = true;

            Image logoImg = CreateImageChild("BankLogo", header.transform, 40, 40, COLOR_PRIMARY).GetComponent<Image>();
            TextMeshProUGUI bankNameTxt = CreateText("BankName", header.transform, "NGÂN HÀNG", FONT_SIZE_TITLE, COLOR_TEXT_PRIMARY, FontStyles.Bold);

            // --- Divider ---
            CreateDivider(card.transform);

            // --- Label "Người nhận" ---
            CreateText("LblRecipient", card.transform, "NGƯỜI NHẬN", FONT_SIZE_LABEL, COLOR_TEXT_MUTED, FontStyles.Normal);

            // --- Tên người nhận ---
            TextMeshProUGUI recipientNameTxt = CreateText("RecipientName", card.transform, "NGUYEN VAN A", FONT_SIZE_BODY, COLOR_TEXT_PRIMARY, FontStyles.Bold);

            // --- Số tài khoản ---
            TextMeshProUGUI recipientAccTxt = CreateText("RecipientAcc", card.transform, "•••• •••• 1234", FONT_SIZE_SMALL, COLOR_TEXT_SECONDARY);

            // --- Spacer ---
            CreateSpacer(card.transform, 8);

            // --- Label "Số tiền" ---
            CreateText("LblAmount", card.transform, "SỐ TIỀN CHUYỂN", FONT_SIZE_LABEL, COLOR_TEXT_MUTED);

            // --- Số tiền (TO + ĐỎ) ---
            TextMeshProUGUI amountTxt = CreateText("Amount", card.transform, "5.000.000 VND", 36f, COLOR_DANGER, FontStyles.Bold);

            // --- Spacer ---
            CreateSpacer(card.transform, 4);

            // --- Phí giao dịch ---
            TextMeshProUGUI feeTxt = CreateText("Fee", card.transform, "Phí: Miễn phí", FONT_SIZE_SMALL, COLOR_TEXT_SECONDARY);

            // --- Nội dung chuyển khoản ---
            CreateText("LblContent", card.transform, "NỘI DUNG", FONT_SIZE_LABEL, COLOR_TEXT_MUTED);
            TextMeshProUGUI msgTxt = CreateText("TransferMsg", card.transform, "Phi xac thuc ho so", FONT_SIZE_BODY, COLOR_TEXT_PRIMARY);

            // --- Spacer ---
            CreateSpacer(card.transform, 12);

            // --- Nút Xác Nhận ---
            Button confirmBtn = CreateButton("ConfirmBtn", card.transform, "XÁC NHẬN CHUYỂN KHOẢN", COLOR_SUCCESS, Color.white, 54f);

            // --- Nút Huỷ ---
            Button cancelBtn = CreateButton("CancelBtn", card.transform, "Huỷ bỏ", new Color(0, 0, 0, 0), COLOR_TEXT_SECONDARY, 40f);

            // --- Gắn Script ---
            FakeBankTransferUI script = panel.AddComponent<FakeBankTransferUI>();
            script.bankLogo = logoImg;
            script.bankNameText = bankNameTxt;
            script.recipientNameText = recipientNameTxt;
            script.recipientAccountText = recipientAccTxt;
            script.amountText = amountTxt;
            script.feeText = feeTxt;
            script.messageText = msgTxt;
            script.confirmButton = confirmBtn;
            script.cancelButton = cancelBtn;

            panel.SetActive(false);
            return script;
        }

        // ============================================================
        //  2. OTP INPUT PANEL
        // ============================================================

        private FakeOTPInputUI BuildOTPPanel(Transform root)
        {
            GameObject panel = CreateFullscreenPanel("OTPInputPanel", root, COLOR_DARK_BG);

            // Card chính
            GameObject card = CreateCard("OTPCard", panel.transform, 420f, 480f);
            var cardLayout = card.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(cardLayout, 16f, new RectOffset(32, 32, 32, 32));

            // Icon khoá
            CreateImageChild("LockIcon", card.transform, 56, 56, COLOR_PRIMARY);

            // Tiêu đề
            TextMeshProUGUI titleTxt = CreateText("Title", card.transform, "Xác Thực Giao Dịch", FONT_SIZE_TITLE, COLOR_TEXT_PRIMARY, FontStyles.Bold);
            titleTxt.alignment = TextAlignmentOptions.Center;

            // Mô tả
            TextMeshProUGUI descTxt = CreateText("Description", card.transform, "Mã OTP đã được gửi về số\n****1234", FONT_SIZE_SMALL, COLOR_TEXT_SECONDARY);
            descTxt.alignment = TextAlignmentOptions.Center;

            CreateSpacer(card.transform, 12);

            // 6 ô nhập OTP
            GameObject otpRow = CreateLayoutChild("OTPRow", card.transform, 0, 60);
            var otpLayout = otpRow.AddComponent<HorizontalLayoutGroup>();
            otpLayout.spacing = 10f;
            otpLayout.childAlignment = TextAnchor.MiddleCenter;
            otpLayout.childControlWidth = false;
            otpLayout.childControlHeight = true;
            otpLayout.childForceExpandWidth = false;

            TMP_InputField[] otpFields = new TMP_InputField[6];
            for (int i = 0; i < 6; i++)
            {
                otpFields[i] = CreateOTPDigitField($"OTP_{i}", otpRow.transform);
            }

            CreateSpacer(card.transform, 8);

            // Bộ đếm ngược
            TextMeshProUGUI timerTxt = CreateText("Timer", card.transform, "Mã hết hạn sau: 02:00", FONT_SIZE_SMALL, COLOR_DANGER);
            timerTxt.alignment = TextAlignmentOptions.Center;

            CreateSpacer(card.transform, 8);

            // Nút Xác nhận
            Button verifyBtn = CreateButton("VerifyBtn", card.transform, "XÁC NHẬN", COLOR_PRIMARY, Color.white, 50f);

            // Nút Gửi lại
            Button resendBtn = CreateButton("ResendBtn", card.transform, "Gửi lại mã", new Color(0, 0, 0, 0), COLOR_PRIMARY, 36f);

            // Gắn Script
            FakeOTPInputUI script = panel.AddComponent<FakeOTPInputUI>();
            script.titleText = titleTxt;
            script.descriptionText = descTxt;
            script.timerText = timerTxt;
            script.otpInputFields = otpFields;
            script.verifyButton = verifyBtn;
            script.resendButton = resendBtn;

            panel.SetActive(false);
            return script;
        }

        // ============================================================
        //  3. CAMERA PANEL
        // ============================================================

        private FakeCameraUI BuildCameraPanel(Transform root)
        {
            // Nền đen toàn màn hình (giả camera feed)
            GameObject panel = CreateFullscreenPanel("CameraPanel", root, Color.black);

            // --- Khung CCCD (hình chữ nhật) ---
            GameObject cccdFrame = CreateFrameOverlay("CCCDFrame", panel.transform, 400f, 260f, false);

            // --- Khung Face (hình oval / tròn) ---
            GameObject faceFrame = CreateFrameOverlay("FaceFrame", panel.transform, 280f, 360f, true);

            // --- Text hướng dẫn ---
            GameObject instrGo = CreateUIObject("InstructionArea", panel.transform);
            RectTransform instrRect = instrGo.GetComponent<RectTransform>();
            instrRect.anchorMin = new Vector2(0, 0.08f);
            instrRect.anchorMax = new Vector2(1, 0.22f);
            instrRect.offsetMin = Vector2.zero;
            instrRect.offsetMax = Vector2.zero;

            Image instrBg = instrGo.AddComponent<Image>();
            instrBg.color = new Color(0, 0, 0, 0.6f);

            TextMeshProUGUI instrTxt = CreateText("InstructionText", instrGo.transform,
                "Đặt CCCD trong khung hình", FONT_SIZE_BODY, COLOR_TEXT_PRIMARY);
            instrTxt.alignment = TextAlignmentOptions.Center;
            RectTransform instrTxtRect = instrTxt.GetComponent<RectTransform>();
            instrTxtRect.anchorMin = Vector2.zero;
            instrTxtRect.anchorMax = Vector2.one;
            instrTxtRect.offsetMin = new Vector2(16, 8);
            instrTxtRect.offsetMax = new Vector2(-16, -8);

            // --- Flash overlay (hiệu ứng chụp) ---
            GameObject flashGo = CreateUIObject("FlashOverlay", panel.transform);
            RectTransform flashRect = flashGo.GetComponent<RectTransform>();
            flashRect.anchorMin = Vector2.zero;
            flashRect.anchorMax = Vector2.one;
            flashRect.offsetMin = Vector2.zero;
            flashRect.offsetMax = Vector2.zero;
            Image flashImg = flashGo.AddComponent<Image>();
            flashImg.color = new Color(1, 1, 1, 0); // Trong suốt, sẽ flash trắng khi chụp
            flashImg.raycastTarget = false;

            // --- Nút Chụp (tròn, dưới cùng) ---
            GameObject captureBtnGo = CreateUIObject("CaptureBtn", panel.transform);
            RectTransform captureRect = captureBtnGo.GetComponent<RectTransform>();
            captureRect.anchorMin = new Vector2(0.5f, 0f);
            captureRect.anchorMax = new Vector2(0.5f, 0f);
            captureRect.pivot = new Vector2(0.5f, 0f);
            captureRect.anchoredPosition = new Vector2(0, 30f);
            captureRect.sizeDelta = new Vector2(80f, 80f);

            Image captureBg = captureBtnGo.AddComponent<Image>();
            captureBg.color = Color.white;
            Button captureBtn = captureBtnGo.AddComponent<Button>();
            captureBtn.targetGraphic = captureBg;

            // Vòng tròn trong (nhỏ hơn) cho nút chụp
            GameObject innerCircle = CreateUIObject("InnerCircle", captureBtnGo.transform);
            RectTransform innerRect = innerCircle.GetComponent<RectTransform>();
            innerRect.anchorMin = new Vector2(0.1f, 0.1f);
            innerRect.anchorMax = new Vector2(0.9f, 0.9f);
            innerRect.offsetMin = Vector2.zero;
            innerRect.offsetMax = Vector2.zero;
            Image innerImg = innerCircle.AddComponent<Image>();
            innerImg.color = new Color(0.9f, 0.9f, 0.9f);
            innerImg.raycastTarget = false;

            // --- Nút Flip Camera (góc trên phải) ---
            GameObject flipGo = CreateUIObject("FlipBtn", panel.transform);
            RectTransform flipRect = flipGo.GetComponent<RectTransform>();
            flipRect.anchorMin = new Vector2(1, 1);
            flipRect.anchorMax = new Vector2(1, 1);
            flipRect.pivot = new Vector2(1, 1);
            flipRect.anchoredPosition = new Vector2(-20, -20);
            flipRect.sizeDelta = new Vector2(50, 50);

            Image flipBg = flipGo.AddComponent<Image>();
            flipBg.color = new Color(0.3f, 0.3f, 0.3f, 0.7f);
            Button flipBtn = flipGo.AddComponent<Button>();
            flipBtn.targetGraphic = flipBg;

            TextMeshProUGUI flipTxt = CreateText("FlipLabel", flipGo.transform, "↻", 28, Color.white, FontStyles.Bold);
            flipTxt.alignment = TextAlignmentOptions.Center;
            RectTransform flipTxtRect = flipTxt.GetComponent<RectTransform>();
            flipTxtRect.anchorMin = Vector2.zero;
            flipTxtRect.anchorMax = Vector2.one;
            flipTxtRect.offsetMin = Vector2.zero;
            flipTxtRect.offsetMax = Vector2.zero;

            // Gắn Script
            FakeCameraUI script = panel.AddComponent<FakeCameraUI>();
            script.cccdFrame = cccdFrame;
            script.faceFrame = faceFrame;
            script.instructionText = instrTxt;
            script.flashOverlay = flashImg;
            script.captureButton = captureBtn;
            script.flipCameraButton = flipBtn;

            panel.SetActive(false);
            return script;
        }

        // ============================================================
        //  4. WEB BROWSER PANEL
        // ============================================================

        private FakeWebBrowserUI BuildBrowserPanel(Transform root)
        {
            GameObject panel = CreateFullscreenPanel("BrowserPanel", root, COLOR_DARK_BG);

            // === Container chính ===
            GameObject container = CreateUIObject("BrowserContainer", panel.transform);
            RectTransform containerRect = container.GetComponent<RectTransform>();
            containerRect.anchorMin = new Vector2(0.05f, 0.05f);
            containerRect.anchorMax = new Vector2(0.95f, 0.95f);
            containerRect.offsetMin = Vector2.zero;
            containerRect.offsetMax = Vector2.zero;
            Image containerBg = container.AddComponent<Image>();
            containerBg.color = COLOR_CARD_BG;

            var containerLayout = container.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(containerLayout, 0, new RectOffset(0, 0, 0, 0));

            // --- Address Bar ---
            GameObject addressBar = CreateLayoutChild("AddressBar", container.transform, 0, 50);
            Image addressBarBg = addressBar.GetComponent<Image>();
            if (addressBarBg == null) addressBarBg = addressBar.AddComponent<Image>();
            addressBarBg.color = new Color(0.22f, 0.23f, 0.26f);

            var addressLayout = addressBar.AddComponent<HorizontalLayoutGroup>();
            addressLayout.spacing = 8f;
            addressLayout.childAlignment = TextAnchor.MiddleLeft;
            addressLayout.padding = new RectOffset(12, 12, 6, 6);
            addressLayout.childControlWidth = false;
            addressLayout.childControlHeight = true;
            addressLayout.childForceExpandWidth = false;

            // Icon ổ khoá
            Image lockIcon = CreateImageChild("LockIcon", addressBar.transform, 22, 22, COLOR_DANGER).GetComponent<Image>();

            // URL Field
            GameObject urlFieldGo = CreateUIObject("URLField", addressBar.transform);
            urlFieldGo.GetComponent<RectTransform>().sizeDelta = new Vector2(350, 36);
            Image urlFieldBg = urlFieldGo.AddComponent<Image>();
            urlFieldBg.color = COLOR_INPUT_BG;

            // Text Area + Input trong URL
            GameObject urlTextArea = CreateUIObject("Text Area", urlFieldGo.transform);
            RectTransform urlTARect = urlTextArea.GetComponent<RectTransform>();
            urlTARect.anchorMin = Vector2.zero;
            urlTARect.anchorMax = Vector2.one;
            urlTARect.offsetMin = new Vector2(8, 2);
            urlTARect.offsetMax = new Vector2(-8, -2);

            TextMeshProUGUI urlTxt = CreateText("URLText", urlTextArea.transform, "https://example.com", FONT_SIZE_SMALL, COLOR_TEXT_PRIMARY);
            urlTxt.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform urlTxtRect = urlTxt.GetComponent<RectTransform>();
            urlTxtRect.anchorMin = Vector2.zero;
            urlTxtRect.anchorMax = Vector2.one;
            urlTxtRect.offsetMin = Vector2.zero;
            urlTxtRect.offsetMax = Vector2.zero;

            TMP_InputField urlInput = urlFieldGo.AddComponent<TMP_InputField>();
            urlInput.textComponent = urlTxt;
            urlInput.textViewport = urlTARect;
            urlInput.interactable = false; // URL dùng để hiển thị, không cho sửa

            // Nút X đóng trình duyệt
            GameObject closeBtnGo = CreateUIObject("CloseBtn", addressBar.transform);
            closeBtnGo.GetComponent<RectTransform>().sizeDelta = new Vector2(36, 36);
            Image closeBtnBg = closeBtnGo.AddComponent<Image>();
            closeBtnBg.color = COLOR_DANGER;
            Button closeBtn = closeBtnGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeBtnBg;
            TextMeshProUGUI closeTxt = CreateText("X", closeBtnGo.transform, "✕", 20, Color.white, FontStyles.Bold);
            closeTxt.alignment = TextAlignmentOptions.Center;
            RectTransform closeTxtRect = closeTxt.GetComponent<RectTransform>();
            closeTxtRect.anchorMin = Vector2.zero;
            closeTxtRect.anchorMax = Vector2.one;
            closeTxtRect.offsetMin = Vector2.zero;
            closeTxtRect.offsetMax = Vector2.zero;

            // --- Web Content Area ---
            GameObject contentArea = CreateLayoutChild("ContentArea", container.transform, 0, 0);
            contentArea.GetComponent<LayoutElement>().flexibleHeight = 1;
            Image contentBg = contentArea.GetComponent<Image>();
            if (contentBg == null) contentBg = contentArea.AddComponent<Image>();
            contentBg.color = new Color(0.95f, 0.95f, 0.97f); // Web page sáng

            var contentLayout = contentArea.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(contentLayout, 16f, new RectOffset(24, 24, 24, 24));

            // Page Title
            TextMeshProUGUI pageTitleTxt = CreateText("PageTitle", contentArea.transform, "Trang Web", FONT_SIZE_TITLE,
                new Color(0.15f, 0.15f, 0.15f), FontStyles.Bold);
            pageTitleTxt.alignment = TextAlignmentOptions.Center;

            CreateSpacer(contentArea.transform, 8);

            // --- Login Form ---
            GameObject loginForm = CreateUIObject("LoginForm", contentArea.transform);
            var loginLayout = loginForm.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(loginLayout, 12f, new RectOffset(16, 16, 16, 16));

            CreateText("LblUser", loginForm.transform, "Tên đăng nhập / Email", FONT_SIZE_SMALL, new Color(0.3f, 0.3f, 0.3f));
            CreateInputField("UsernameField", loginForm.transform, "Nhập tên đăng nhập...", 44);
            CreateText("LblPass", loginForm.transform, "Mật khẩu", FONT_SIZE_SMALL, new Color(0.3f, 0.3f, 0.3f));
            CreateInputField("PasswordField", loginForm.transform, "Nhập mật khẩu...", 44);

            // --- Reward Content ---
            GameObject rewardContent = CreateUIObject("RewardContent", contentArea.transform);
            var rewardLayout = rewardContent.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(rewardLayout, 12f, new RectOffset(16, 16, 24, 16));

            CreateText("RewardEmoji", rewardContent.transform, "🎉", 48, Color.white);
            var emojiTxt = rewardContent.transform.Find("RewardEmoji").GetComponent<TextMeshProUGUI>();
            emojiTxt.alignment = TextAlignmentOptions.Center;

            CreateText("RewardTitle", rewardContent.transform, "CHÚC MỪNG BẠN ĐÃ TRÚNG THƯỞNG!", FONT_SIZE_BODY,
                COLOR_DANGER, FontStyles.Bold).alignment = TextAlignmentOptions.Center;
            CreateText("RewardDesc", rewardContent.transform, "Bạn đã được chọn nhận giải thưởng trị giá 500.000.000đ.\nNhấn nút bên dưới để nhận ngay!", FONT_SIZE_SMALL,
                new Color(0.3f, 0.3f, 0.3f)).alignment = TextAlignmentOptions.Center;

            rewardContent.SetActive(false); // Mặc định ẩn, bật khi cần

            // --- Nút hành động ---
            Button actionBtn = CreateButton("ActionBtn", contentArea.transform, "ĐĂNG NHẬP", COLOR_PRIMARY, Color.white, 50f);

            // Gắn Script
            FakeWebBrowserUI script = panel.AddComponent<FakeWebBrowserUI>();
            script.urlInputField = urlInput;
            script.lockIcon = lockIcon;
            script.pageTitleText = pageTitleTxt;
            script.loginForm = loginForm;
            script.rewardContent = rewardContent;
            script.actionButton = actionBtn;
            script.closeButton = closeBtn;

            panel.SetActive(false);
            return script;
        }

        // ============================================================
        //  0. PHONE MESSAGE UI (Chat Panel)
        // ============================================================

        /// <summary>
        /// Dựng toàn bộ giao diện Chat điện thoại:
        /// Header (avatar + tên + trạng thái), ScrollView chứa bong bóng chat,
        /// vùng nhập nháp, nút Gửi.
        /// Đồng thời tạo MessageBubble Prefab và wire vào PhoneChatController.
        /// </summary>
        private void BuildPhoneMessageUI(Transform root)
        {
            // === Panel toàn màn hình ===
            GameObject panel = CreateFullscreenPanel("PhoneChatPanel", root, new Color(0.07f, 0.07f, 0.09f));

            var panelLayout = panel.AddComponent<VerticalLayoutGroup>();
            SetupVerticalLayout(panelLayout, 0, new RectOffset(0, 0, 0, 0));

            // === Header ===
            GameObject header = CreateLayoutChild("ChatHeader", panel.transform, 0, 72);
            Image headerBg = header.AddComponent<Image>();
            headerBg.color = new Color(0.12f, 0.13f, 0.16f);

            var headerLayout = header.AddComponent<HorizontalLayoutGroup>();
            headerLayout.spacing = 12f;
            headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.padding = new RectOffset(16, 16, 12, 12);
            headerLayout.childControlWidth = false;
            headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false;

            // Avatar tròn
            GameObject avatarGo = CreateImageChild("Avatar", header.transform, 44, 44, COLOR_PRIMARY);

            // Tên + trạng thái
            GameObject nameGroup = CreateUIObject("NameGroup", header.transform);
            nameGroup.GetComponent<RectTransform>().sizeDelta = new Vector2(200, 44);
            var nameGroupLayout = nameGroup.AddComponent<VerticalLayoutGroup>();
            nameGroupLayout.childAlignment = TextAnchor.MiddleLeft;
            nameGroupLayout.childControlWidth = true;
            nameGroupLayout.childControlHeight = false;
            nameGroupLayout.childForceExpandWidth = true;

            TextMeshProUGUI contactNameTxt = CreateText("ContactName", nameGroup.transform,
                "Nguyễn Văn Đạt", FONT_SIZE_BODY, COLOR_TEXT_PRIMARY, FontStyles.Bold);
            TextMeshProUGUI statusTxt = CreateText("Status", nameGroup.transform,
                "🟢 Đang hoạt động", FONT_SIZE_SMALL, new Color(0.25f, 0.80f, 0.40f));

            // === Scroll View (vùng chứa bong bóng chat) ===
            GameObject scrollGo = CreateUIObject("ChatScrollView", panel.transform);
            LayoutElement scrollLE = scrollGo.AddComponent<LayoutElement>();
            scrollLE.flexibleHeight = 1;
            scrollLE.flexibleWidth = 1;

            ScrollRect scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 30;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;

            // Viewport
            GameObject viewportGo = CreateUIObject("Viewport", scrollGo.transform);
            RectTransform viewportRect = viewportGo.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            viewportGo.AddComponent<RectMask2D>();
            scrollRect.viewport = viewportRect;

            // Content container
            GameObject contentGo = CreateUIObject("Content", viewportGo.transform);
            RectTransform contentRect = contentGo.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1);
            contentRect.anchorMax = new Vector2(1, 1);
            contentRect.pivot = new Vector2(0.5f, 1);
            contentRect.offsetMin = Vector2.zero;
            contentRect.offsetMax = Vector2.zero;

            var contentLayout = contentGo.AddComponent<VerticalLayoutGroup>();
            contentLayout.spacing = 8f;
            contentLayout.padding = new RectOffset(12, 12, 12, 12);
            contentLayout.childAlignment = TextAnchor.LowerCenter;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = false;
            contentLayout.childForceExpandWidth = true;

            ContentSizeFitter contentFitter = contentGo.AddComponent<ContentSizeFitter>();
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = contentRect;

            // === Typing Indicator + Draft Bar ===
            GameObject bottomBar = CreateLayoutChild("BottomBar", panel.transform, 0, 80);
            Image bottomBg = bottomBar.AddComponent<Image>();
            bottomBg.color = new Color(0.12f, 0.13f, 0.16f);

            var bottomLayout = bottomBar.AddComponent<HorizontalLayoutGroup>();
            bottomLayout.spacing = 10f;
            bottomLayout.childAlignment = TextAnchor.MiddleCenter;
            bottomLayout.padding = new RectOffset(14, 14, 12, 12);
            bottomLayout.childControlWidth = false;
            bottomLayout.childControlHeight = true;
            bottomLayout.childForceExpandWidth = false;

            // Text nháp (flex)
            GameObject draftFieldGo = CreateUIObject("DraftField", bottomBar.transform);
            Image draftBg = draftFieldGo.AddComponent<Image>();
            draftBg.color = new Color(0.22f, 0.23f, 0.27f);
            LayoutElement draftLE = draftFieldGo.AddComponent<LayoutElement>();
            draftLE.flexibleWidth = 1;
            draftLE.preferredHeight = 44;

            GameObject draftTextArea = CreateUIObject("Text Area", draftFieldGo.transform);
            RectTransform dtaRect = draftTextArea.GetComponent<RectTransform>();
            dtaRect.anchorMin = Vector2.zero;
            dtaRect.anchorMax = Vector2.one;
            dtaRect.offsetMin = new Vector2(12, 4);
            dtaRect.offsetMax = new Vector2(-12, -4);

            TextMeshProUGUI draftTxt = CreateText("DraftText", draftTextArea.transform,
                "Nhập tin nhắn...", FONT_SIZE_BODY, COLOR_TEXT_SECONDARY);
            draftTxt.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform draftTxtRect = draftTxt.GetComponent<RectTransform>();
            draftTxtRect.anchorMin = Vector2.zero;
            draftTxtRect.anchorMax = Vector2.one;
            draftTxtRect.offsetMin = Vector2.zero;
            draftTxtRect.offsetMax = Vector2.zero;
            var draftTxtLE = draftTxt.GetComponent<LayoutElement>();
            if (draftTxtLE != null) DestroyImmediate(draftTxtLE);

            // Nút Gửi
            GameObject sendBtnGo = CreateUIObject("SendBtn", bottomBar.transform);
            sendBtnGo.GetComponent<RectTransform>().sizeDelta = new Vector2(56, 56);
            Image sendBg = sendBtnGo.AddComponent<Image>();
            sendBg.color = COLOR_PRIMARY;
            Button sendBtn = sendBtnGo.AddComponent<Button>();
            sendBtn.targetGraphic = sendBg;

            TextMeshProUGUI sendTxt = CreateText("SendLabel", sendBtnGo.transform, "➤", 24, Color.white, FontStyles.Bold);
            sendTxt.alignment = TextAlignmentOptions.Center;
            RectTransform sendTxtRect = sendTxt.GetComponent<RectTransform>();
            sendTxtRect.anchorMin = Vector2.zero;
            sendTxtRect.anchorMax = Vector2.one;
            sendTxtRect.offsetMin = Vector2.zero;
            sendTxtRect.offsetMax = Vector2.zero;
            var sendTxtLE = sendTxt.GetComponent<LayoutElement>();
            if (sendTxtLE != null) DestroyImmediate(sendTxtLE);

            // === Gán vào PhoneChatController ===
            PhoneChatController chatCtrl = panel.GetComponent<PhoneChatController>();
            if (chatCtrl == null) chatCtrl = panel.AddComponent<PhoneChatController>();

            chatCtrl.chatContentContainer = contentRect;
            chatCtrl.chatScrollRect = scrollRect;
            chatCtrl.draftText = draftTxt;
            chatCtrl.sendButton = sendBtn;

            // === Tạo MessageBubble Prefab inline (gắn vào panel, ẩn đi) ===
            chatCtrl.messageBubblePrefab = BuildMessageBubblePrefab(panel.transform);

            panel.SetActive(false);
            Debug.Log("[ScamUISetupHelper] ✅ PhoneChatPanel đã được dựng.");
        }

        /// <summary>
        /// Tạo GameObject dùng làm MessageBubble Prefab.
        /// Được gắn vào panel cha và ẩn đi — PhoneChatController sẽ Instantiate
        /// nó vào Content khi có tin nhắn mới.
        /// </summary>
        private GameObject BuildMessageBubblePrefab(Transform parent)
        {
            GameObject bubble = CreateUIObject("MessageBubble_Template", parent);
            bubble.SetActive(false);

            var rowLayout = bubble.AddComponent<HorizontalLayoutGroup>();
            rowLayout.spacing = 8f;
            rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = false;
            rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false;
            rowLayout.padding = new RectOffset(0, 0, 2, 2);

            // Avatar nhỏ (hiển thị cho tin nhắn nhận)
            GameObject avatarGo = CreateUIObject("BubbleAvatar", bubble.transform);
            avatarGo.GetComponent<RectTransform>().sizeDelta = new Vector2(32, 32);
            Image avatarImg = avatarGo.AddComponent<Image>();
            avatarImg.color = COLOR_PRIMARY;
            LayoutElement avatarLE = avatarGo.AddComponent<LayoutElement>();
            avatarLE.preferredWidth = 32;
            avatarLE.preferredHeight = 32;

            // Bong bóng nội dung
            GameObject bgGo = CreateUIObject("BubbleBg", bubble.transform);
            Image bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.88f, 0.88f, 0.88f);
            LayoutElement bgLE = bgGo.AddComponent<LayoutElement>();
            bgLE.preferredWidth = 260;

            ContentSizeFitter bgFitter = bgGo.AddComponent<ContentSizeFitter>();
            bgFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            bgFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var bgLayout = bgGo.AddComponent<VerticalLayoutGroup>();
            bgLayout.padding = new RectOffset(12, 12, 8, 8);
            bgLayout.spacing = 4f;
            bgLayout.childControlWidth = true;
            bgLayout.childControlHeight = false;
            bgLayout.childForceExpandWidth = true;

            // Text nội dung
            TextMeshProUGUI msgTxt = CreateText("BubbleMsgText", bgGo.transform, "Nội dung tin nhắn", FONT_SIZE_BODY, Color.black);
            msgTxt.enableWordWrapping = true;
            msgTxt.alignment = TextAlignmentOptions.MidlineLeft;

            // Timestamp
            TextMeshProUGUI tsTxt = CreateText("BubbleTimestamp", bgGo.transform, "12:00", FONT_SIZE_SMALL, COLOR_TEXT_MUTED);
            tsTxt.alignment = TextAlignmentOptions.MidlineRight;

            // ContentSizeFitter cho toàn bộ bubble row
            ContentSizeFitter rowFitter = bubble.AddComponent<ContentSizeFitter>();
            rowFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Gắn PhoneMessageUI
            PhoneMessageUI msgUI = bubble.AddComponent<PhoneMessageUI>();
            msgUI.messageText = msgTxt;
            msgUI.timestampText = tsTxt;
            msgUI.avatarImage = avatarImg;
            msgUI.bubbleBackground = bgImg;
            msgUI.alignmentGroup = rowLayout;
            msgUI.bubbleRect = bgGo.GetComponent<RectTransform>();

            return bubble;
        }

        // ============================================================
        //  HELPER: Tạo Khung overlay cho Camera
        // ============================================================
        private GameObject CreateFrameOverlay(string name, Transform parent, float width, float height, bool isOval)
        {
            GameObject frame = CreateUIObject(name, parent);
            RectTransform frameRect = frame.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(0.5f, 0.5f);
            frameRect.anchorMax = new Vector2(0.5f, 0.5f);
            frameRect.pivot = new Vector2(0.5f, 0.5f);
            frameRect.sizeDelta = new Vector2(width, height);

            // Viền khung (dùng Outline Image)
            Image frameBorder = frame.AddComponent<Image>();
            frameBorder.color = new Color(1, 1, 1, 0.05f); // Gần trong suốt
            frameBorder.raycastTarget = false;

            // 4 góc bo
            float cornerSize = 40f;
            Color cornerColor = new Color(1, 1, 1, 0.8f);

            // Góc trên trái
            CreateCornerMark(frame.transform, "TopLeft", new Vector2(0, 1), new Vector2(0, 1), cornerSize, cornerColor, false, false);
            // Góc trên phải
            CreateCornerMark(frame.transform, "TopRight", new Vector2(1, 1), new Vector2(1, 1), cornerSize, cornerColor, true, false);
            // Góc dưới trái
            CreateCornerMark(frame.transform, "BottomLeft", new Vector2(0, 0), new Vector2(0, 0), cornerSize, cornerColor, false, true);
            // Góc dưới phải
            CreateCornerMark(frame.transform, "BottomRight", new Vector2(1, 0), new Vector2(1, 0), cornerSize, cornerColor, true, true);

            return frame;
        }

        private void CreateCornerMark(Transform parent, string name, Vector2 anchor, Vector2 pivot, float size, Color color, bool flipX, bool flipY)
        {
            // Thanh ngang
            GameObject hBar = CreateUIObject(name + "_H", parent);
            RectTransform hRect = hBar.GetComponent<RectTransform>();
            hRect.anchorMin = anchor;
            hRect.anchorMax = anchor;
            hRect.pivot = pivot;
            hRect.sizeDelta = new Vector2(size, 3f);
            hRect.anchoredPosition = Vector2.zero;
            Image hImg = hBar.AddComponent<Image>();
            hImg.color = color;
            hImg.raycastTarget = false;

            // Thanh dọc
            GameObject vBar = CreateUIObject(name + "_V", parent);
            RectTransform vRect = vBar.GetComponent<RectTransform>();
            vRect.anchorMin = anchor;
            vRect.anchorMax = anchor;
            vRect.pivot = pivot;
            vRect.sizeDelta = new Vector2(3f, size);
            vRect.anchoredPosition = Vector2.zero;
            Image vImg = vBar.AddComponent<Image>();
            vImg.color = color;
            vImg.raycastTarget = false;
        }

        // ============================================================
        //  SHARED UI BUILDERS
        // ============================================================

        private GameObject FindOrCreateCanvas(string canvasName, int sortOrder)
        {
            GameObject existing = GameObject.Find(canvasName);
            if (existing != null) return existing;

            GameObject go = new GameObject(canvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            return go;
        }

        private GameObject CreateFullscreenPanel(string name, Transform parent, Color bgColor)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Image bg = go.AddComponent<Image>();
            bg.color = bgColor;
            return go;
        }

        private GameObject CreateCard(string name, Transform parent, float width, float height)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);

            Image bg = go.AddComponent<Image>();
            bg.color = COLOR_CARD_BG;

            // Content Size Fitter cho card mở rộng theo nội dung
            ContentSizeFitter fitter = go.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            return go;
        }

        private GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string content, float fontSize, Color color, FontStyles style = FontStyles.Normal)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI txt = go.AddComponent<TextMeshProUGUI>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.fontStyle = style;
            txt.enableAutoSizing = false;
            txt.raycastTarget = false;
            txt.alignment = TextAlignmentOptions.MidlineLeft;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = fontSize + 12f;

            return txt;
        }

        private Button CreateButton(string name, Transform parent, string label, Color bgColor, Color textColor, float height)
        {
            GameObject go = CreateUIObject(name, parent);

            Image bg = go.AddComponent<Image>();
            bg.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleWidth = 1;

            TextMeshProUGUI txt = CreateText("Label", go.transform, label, FONT_SIZE_BODY, textColor, FontStyles.Bold);
            txt.alignment = TextAlignmentOptions.Center;
            RectTransform txtRect = txt.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;
            // Xoá LayoutElement trên text con (button tự quản kích thước)
            var txtLE = txt.GetComponent<LayoutElement>();
            if (txtLE != null) DestroyImmediate(txtLE);

            return btn;
        }

        private GameObject CreateImageChild(string name, Transform parent, float w, float h, Color color)
        {
            GameObject go = CreateUIObject(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);
            Image img = go.AddComponent<Image>();
            img.color = color;

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;

            return go;
        }

        private void CreateDivider(Transform parent)
        {
            GameObject go = CreateUIObject("Divider", parent);
            Image img = go.AddComponent<Image>();
            img.color = new Color(1, 1, 1, 0.1f);

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = 1f;
            le.flexibleWidth = 1;
        }

        private void CreateSpacer(Transform parent, float height)
        {
            GameObject go = CreateUIObject("Spacer", parent);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
        }

        private GameObject CreateLayoutChild(string name, Transform parent, float prefWidth, float prefHeight)
        {
            GameObject go = CreateUIObject(name, parent);
            LayoutElement le = go.AddComponent<LayoutElement>();
            if (prefWidth > 0) le.preferredWidth = prefWidth;
            if (prefHeight > 0) le.preferredHeight = prefHeight;
            le.flexibleWidth = 1;
            return go;
        }

        private TMP_InputField CreateOTPDigitField(string name, Transform parent)
        {
            GameObject go = CreateUIObject(name, parent);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(48, 56);

            Image bg = go.AddComponent<Image>();
            bg.color = COLOR_INPUT_BG;

            // Text Area
            GameObject textArea = CreateUIObject("Text Area", go.transform);
            RectTransform taRect = textArea.GetComponent<RectTransform>();
            taRect.anchorMin = Vector2.zero;
            taRect.anchorMax = Vector2.one;
            taRect.offsetMin = new Vector2(4, 4);
            taRect.offsetMax = new Vector2(-4, -4);

            TextMeshProUGUI txt = CreateText("Text", textArea.transform, "", 28, COLOR_TEXT_PRIMARY, FontStyles.Bold);
            txt.alignment = TextAlignmentOptions.Center;
            RectTransform txtRect = txt.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;
            var txtLE = txt.GetComponent<LayoutElement>();
            if (txtLE != null) DestroyImmediate(txtLE);

            TMP_InputField inputField = go.AddComponent<TMP_InputField>();
            inputField.textComponent = txt;
            inputField.textViewport = taRect;
            inputField.characterLimit = 1;
            inputField.contentType = TMP_InputField.ContentType.IntegerNumber;

            // Đường gạch chân
            GameObject underline = CreateUIObject("Underline", go.transform);
            RectTransform ulRect = underline.GetComponent<RectTransform>();
            ulRect.anchorMin = new Vector2(0.15f, 0);
            ulRect.anchorMax = new Vector2(0.85f, 0);
            ulRect.pivot = new Vector2(0.5f, 0);
            ulRect.sizeDelta = new Vector2(0, 3);
            ulRect.anchoredPosition = new Vector2(0, 4);
            Image ulImg = underline.AddComponent<Image>();
            ulImg.color = COLOR_PRIMARY;
            ulImg.raycastTarget = false;

            return inputField;
        }

        private void CreateInputField(string name, Transform parent, string placeholder, float height)
        {
            GameObject go = CreateUIObject(name, parent);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.90f, 0.91f, 0.93f);

            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleWidth = 1;

            // Text Area
            GameObject textArea = CreateUIObject("Text Area", go.transform);
            RectTransform taRect = textArea.GetComponent<RectTransform>();
            taRect.anchorMin = Vector2.zero;
            taRect.anchorMax = Vector2.one;
            taRect.offsetMin = new Vector2(12, 4);
            taRect.offsetMax = new Vector2(-12, -4);

            TextMeshProUGUI txt = CreateText("Text", textArea.transform, "", FONT_SIZE_BODY, new Color(0.15f, 0.15f, 0.15f));
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform txtRect = txt.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = Vector2.zero;
            txtRect.offsetMax = Vector2.zero;
            var txtLE = txt.GetComponent<LayoutElement>();
            if (txtLE != null) DestroyImmediate(txtLE);

            // Placeholder
            TextMeshProUGUI phTxt = CreateText("Placeholder", textArea.transform, placeholder, FONT_SIZE_BODY, new Color(0.6f, 0.6f, 0.6f));
            phTxt.fontStyle = FontStyles.Italic;
            phTxt.alignment = TextAlignmentOptions.MidlineLeft;
            RectTransform phRect = phTxt.GetComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.offsetMin = Vector2.zero;
            phRect.offsetMax = Vector2.zero;
            var phLE = phTxt.GetComponent<LayoutElement>();
            if (phLE != null) DestroyImmediate(phLE);

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.textComponent = txt;
            input.placeholder = phTxt;
            input.textViewport = taRect;
        }

        private void SetupVerticalLayout(VerticalLayoutGroup layout, float spacing, RectOffset padding)
        {
            layout.spacing = spacing;
            layout.padding = padding;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }
    }
}
