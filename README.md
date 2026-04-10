# ASM-Unity-VR — Anti-Scam VR Training Application

A VR-based anti-scam detection and prevention training application built with Unity, featuring voice AI, real-time conversation analysis, hand gesture recognition, and immersive scenario simulation. Designed for Meta Quest headsets.

## Features

- **Voice AI & Speaker Verification** — Real-time speech-to-text via Wit.AI, speaker identification using Unity Sentis voice embeddings, and voice activity detection (VAD)
- **AI-Powered Scam Detection** — Analyzes conversations in real time using Groq API (Llama 3.3 70B) to assess threat levels and provide explanations
- **Interactive Story System** — Node-based visual narrative engine with branching logic, multi-language support, and a built-in story editor
- **Hand Pose & Gesture Recognition** — ML-based hand gesture detection for intuitive VR UI interaction (finger counting for navigation, thumbs up/down for confirmation)
- **Glasses HUD** — Spatial VR UI with waveform visualization, QR code scanning, and web-based scam URL analysis
- **WiFi Communication** — Networked data exchange with companion desktop/mobile app via local network

## Tech Stack

| Component | Technology |
|-----------|-----------|
| Engine | Unity 6000.0.65f1 |
| VR SDK | Meta XR SDK v83.0.3, OpenXR v1.16.1 |
| Render Pipeline | Universal Render Pipeline (URP) v17.0.4 |
| Speech-to-Text | Wit.AI API |
| Scam Analysis | Groq API (Llama 3.3 70B) |
| ML Inference | Unity Sentis v2.5.0 (ONNX models) |
| Target Platform | Android (Meta Quest) |

## Project Structure

```
Assets/
├── Scripts/
│   ├── VoiceAI/          # Voice recognition & speaker verification
│   ├── ScamDetection/    # Real-time threat analysis
│   ├── GlassesHUD/       # XR UI components
│   ├── HandPose/         # Gesture recognition
│   ├── UI/               # Main UI system
│   └── WifiComm/         # Network communication
├── StorySystem/           # Narrative engine (runtime + editor)
├── ModelAI/               # Sentis ONNX models
├── Scenes/
│   ├── Main Sence.unity   # Main gameplay scene
│   └── Story Sence.unity  # Story-driven training
├── Resources/             # Audio, story data, UI assets
└── StreamingAssets/
    └── VoiceModels/       # Voice model files
```

## Prerequisites

- Unity 6000.0.65f1 or later
- Meta Quest headset (Quest 2/3/Pro)
- Meta XR SDK
- API keys for:
  - [Wit.AI](https://wit.ai/) — speech-to-text
  - [Groq](https://groq.com/) — LLM scam analysis

## Getting Started

1. **Clone the repository**
   ```bash
   git clone https://github.com/your-username/ASM-Unity-VR.git
   ```

2. **Open in Unity**
   - Open Unity Hub and add the project
   - Make sure you are using Unity version **6000.0.65f1**

3. **Configure API keys**
   - Set your Wit.AI token in the Voice AI configuration
   - Set your Groq API key in the Scam Detection configuration

4. **Build & Run**
   - Switch build target to **Android**
   - Connect your Meta Quest headset
   - Build and deploy to the device

## Gesture Controls

| Hand | Gesture | Action |
|------|---------|--------|
| Left | Finger count (1-5) | Tab navigation |
| Right | Finger count (1-5) | Item selection |
| Either | Thumbs up | Confirm |
| Either | Thumbs down | Reject |
| Either | Closed fist | Bookmark |

## Architecture Overview

The application follows a modular architecture with separate assembly definitions:

- **VoiceAIManager** orchestrates audio capture, VAD, speaker verification, and speech-to-text
- **ScamDetectionManager** coordinates conversation analysis using accumulated context summaries + recent messages to optimize LLM token usage
- **StorySystemController** drives the narrative engine with JSON-based story data and visual editing tools
- **WiFi Communication** enables data exchange between the VR headset and companion apps on the local network

## License

All rights reserved.
