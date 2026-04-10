using System;
using System.Collections.Generic;
using UnityEngine;

namespace VoiceAI
{
    /// <summary>
    /// Manages the conversation flow by collecting AudioPackets, 
    /// sending them to Wit.ai, and maintaining a chronological interaction history.
    /// </summary>
    public class ConversationManager : MonoBehaviour
    {
        [Header("Dependencies")]
        [SerializeField] private VoiceAIManager voiceManager;
        [SerializeField] private WitAIIntegration witService;
        [SerializeField] private ConversationUI conversationUI;

        [Header("Settings")]
        [SerializeField] private bool processStrangerAudio = true;
        [SerializeField] private bool debugLogs = true;

        // Stores the conversation in chronological order
        private List<DialogueEntry> conversationHistory = new List<DialogueEntry>();

        private void Start()
        {
            if (voiceManager == null) voiceManager = FindObjectOfType<VoiceAIManager>();
            if (witService == null) witService = GetComponent<WitAIIntegration>() ?? FindObjectOfType<WitAIIntegration>();
            if (conversationUI == null) conversationUI = FindObjectOfType<ConversationUI>();

            if (voiceManager != null)
            {
                voiceManager.OnAudioPacketReady += HandleAudioPacket;
            }
            else
            {
                Debug.LogError("[ConversationManager] VoiceAIManager not found!");
            }
        }

        private void OnDestroy()
        {
            if (voiceManager != null)
            {
                voiceManager.OnAudioPacketReady -= HandleAudioPacket;
            }
        }

        private void HandleAudioPacket(AudioPacket packet)
        {
            if (packet == null) return;
            
            // Should we process this packet?
            if (packet.Role == SpeakerRole.STRANGER && !processStrangerAudio)
            {
                if (debugLogs) Debug.Log("[ConversationManager] Ignoring Stranger audio (disabled in settings).");
                return;
            }

            // 1. Create a "Placeholder" entry immediately to preserve order
            DialogueEntry entry = new DialogueEntry
            {
                ID = Guid.NewGuid().ToString(),
                Timestamp = packet.Timestamp,
                Role = packet.Role,
                Content = "Listening...", // Placeholder text
                Status = DialogueStatus.Processing
            };

            conversationHistory.Add(entry);
            
            // Notify UI
            conversationUI?.AddEntry(entry);

            // 2. Send to Wit.ai
            if (witService != null)
            {
                witService.SendAudio(packet.AudioData, 
                    (transcribedText) => 
                    {
                        // Success Callback
                        entry.Content = transcribedText;
                        entry.Status = DialogueStatus.Success;
                        
                        if (string.IsNullOrEmpty(transcribedText))
                        {
                            entry.Content = "(No speech detected)";
                        }

                        // Notify UI to update this specific entry
                        conversationUI?.UpdateEntry(entry);
                        
                        if (debugLogs) Debug.Log($"[{entry.Role}] said: {entry.Content}");
                    },
                    (errorMessage) => 
                    {
                        // Error Callback
                        entry.Content = "(Error recognized)";
                        entry.Status = DialogueStatus.Error;
                        conversationUI?.UpdateEntry(entry);
                    }
                );
            }
            else
            {
                entry.Content = "WitAI Service missing!";
                entry.Status = DialogueStatus.Error;
                conversationUI?.UpdateEntry(entry);
            }
        }

        /// <summary>
        /// Get full conversation history
        /// </summary>
        public List<DialogueEntry> GetHistory()
        {
            return conversationHistory;
        }

        /// <summary>
        /// Clear history
        /// </summary>
        public void ClearHistory()
        {
            conversationHistory.Clear();
            conversationUI?.ClearUI();
        }
    }

    [Serializable]
    public class DialogueEntry
    {
        public string ID;
        public long Timestamp;
        public SpeakerRole Role;
        public string Content;
        public DialogueStatus Status;
    }

    public enum DialogueStatus
    {
        Processing,
        Success,
        Error
    }
}
