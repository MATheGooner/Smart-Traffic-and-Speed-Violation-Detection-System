# Security

## Credentials to replace

These were committed to the repository. **Deleting them from the files does not make them safe**, because they remain in the Git history and in existing copies.

| Credential | Was in | Replace it at | New value goes in |
|---|---|---|---|
| Cloudinary API secret | `CloudinaryService.cs` and compiled files | Cloudinary console | `Cloudinary__CloudName`, `Cloudinary__ApiKey`, `Cloudinary__ApiSecret` |
| Railway MySQL password | `appsettings.Development.json` and build output | Railway | `ConnectionStrings__TrafficControlSystemContext` or `MYSQL*` |
| Local MySQL password | an older build output | Your PC, and anywhere else you used it | `appsettings.Local.json` |
| Wi-Fi password | ESP32 and camera sketches | Your router | `secrets.h` in five folders |

## Keys to create

Make a different random value for each. In PowerShell:

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); ($b | ForEach-Object { $_.ToString("x2") }) -join ""
```

| Key | Backend | Other side |
|---|---|---|
| Central ESP32 | `DeviceKeys__Controller` | its `secrets.h` |
| Each camera | `DeviceKeys__Camera1` to `DeviceKeys__Camera4` | that camera's `secrets.h` |
| Website | `ApiKeys__Dashboard` | `BACKEND_API_KEY` in Vercel |
| Session signing | not used | `SESSION_SECRET` in Vercel |

A missing key, or one under 24 characters, is disabled. The backend names such keys at startup without printing them.

## How access works

- Each device has its own key. A camera can only submit evidence for its own lane.
- The browser never receives the backend key. The website's server adds it after checking the sign-in.
- There is one operator account. Failed sign-ins are slowed down but not blocked, so use a long random password. Vercel's firewall can add a rate limit.
- Photo addresses are hard to guess, but anyone who has one can open the photo.

## Photograph of a person

`Project Backend/Images/DSC00179.JPG` shows an identifiable person. Git no longer tracks it, and nothing in the code uses it. **It is still in the older commits**, so anyone can get it from the public history. Remove it there too, unless that person agreed to publication.
