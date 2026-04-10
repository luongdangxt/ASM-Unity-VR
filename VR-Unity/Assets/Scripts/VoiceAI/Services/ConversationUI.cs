using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VoiceAI
{
    /// <summary>
    /// Displays the conversation history using a ScrollView.
    /// Manages a list of text instances for each dialogue entry.
    /// </summary>
    public class ConversationUI : MonoBehaviour
    {
        [Header("UI Components")]
        [SerializeField] private TMPro.TextMeshProUGUI conversationLogText; // Just a simple Text component
        [SerializeField] private ScrollRect scrollRect;

        [Header("Appearance")]
        [SerializeField] private Color userColor = new Color(0.2f, 0.8f, 1f);
        [SerializeField] private Color strangerColor = new Color(1f, 0.4f, 0.4f);
        [SerializeField] private Color processingColor = Color.gray;

        // Local cache of entries to display
        private List<DialogueEntry> displayEntries = new List<DialogueEntry>();

        public void AddEntry(DialogueEntry entry)
        {
            if (conversationLogText == null) return;
            
            displayEntries.Add(entry);
            UpdateDisplayText();
        }

        public void UpdateEntry(DialogueEntry entry)
        {
            // Update the object reference in our list if needed, 
            // or just trigger redraw since we hold reference
            UpdateDisplayText();
        }

        public void ClearUI()
        {
            displayEntries.Clear();
            if (conversationLogText != null) conversationLogText.text = "";
        }

        private void UpdateDisplayText()
        {
            if (conversationLogText == null) return;

            System.Text.StringBuilder sb = new System.Text.StringBuilder();

            foreach (var entry in displayEntries)
            {
                string colorHex;
                if (entry.Status == DialogueStatus.Processing)
                    colorHex = ColorUtility.ToHtmlStringRGB(processingColor);
                else
                    colorHex = ColorUtility.ToHtmlStringRGB(entry.Role == SpeakerRole.USER ? userColor : strangerColor);

                string rolePrefix = entry.Role == SpeakerRole.USER ? "[USER]" : "[STRANGER]";
                string content = entry.Content;

                // Rich Text formatting
                if (entry.Status == DialogueStatus.Processing)
                {
                    sb.AppendLine($"<color=#{colorHex}><i>{rolePrefix}: {content}</i></color>");
                }
                else
                {
                    sb.AppendLine($"<color=#{colorHex}><b>{rolePrefix}</b>: {content}</color>");
                }
            }

            conversationLogText.text = sb.ToString();
            
            // Auto scroll to bottom
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(ScrollToBottom());
            }
        }

        private System.Collections.IEnumerator ScrollToBottom()
        {
            yield return new WaitForEndOfFrame();
            if (scrollRect != null)
            {
                scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        // Quick setup helper for context menu
        [ContextMenu("Setup Default UI")]
        public void SetupDefaultUI()
        {
            if (conversationLogText == null)
            {
                conversationLogText = GetComponentInChildren<TextMeshProUGUI>();
                if (conversationLogText == null)
                {
                    // Create one if missing
                    GameObject go = new GameObject("LogText");
                    go.transform.SetParent(transform);
                    conversationLogText = go.AddComponent<TextMeshProUGUI>();
                    // Uses default font
                    conversationLogText.fontSize = 24;
                    conversationLogText.alignment = TextAlignmentOptions.BottomLeft;
                    conversationLogText.color = Color.white;
                    
                    RectTransform rt = conversationLogText.rectTransform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.sizeDelta = Vector2.zero;
                }
            }
        }
    }
}
