// Copy this file to secrets.h in the same folder and fill in real values.
// secrets.h is ignored by Git. Never put real values in this example.
#pragma once

#define WIFI_SSID "your-wifi-name"
#define WIFI_PASSWORD "your-wifi-password"

// No trailing slash.
#define BACKEND_BASE_URL "https://your-backend.example.com"

// Each camera has its own key. Must match DeviceKeys__Camera4 on the backend.
#define DEVICE_KEY "replace-with-the-lane-4-camera-key"

// Root certificate (PEM) of the backend's HTTPS certificate. While this is
// empty, traffic is encrypted but the server's identity is not checked.
#define BACKEND_ROOT_CA ""
