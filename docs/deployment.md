# Deployment

Nothing here has been deployed yet. These are the steps to do it.

| Part | Where |
|---|---|
| Website | Vercel |
| Backend | A host that runs Docker containers, such as Railway |
| Database | MySQL 8 |
| Photos | Cloudinary |

The backend stays a separate service because devices upload to it directly and it owns the database. The website's server only passes on the dashboard's own requests.

## Order

1. Rotate the old credentials ([security.md](security.md)).
2. **Back up the existing database**, if you want to keep it.
3. Deploy `Project Backend/` with its Dockerfile. Set the variables from [its README](../Project%20Backend/README.md).
4. Run `dotnet "Traffic Control System.dll" migrate` once, or set `Database__MigrateOnStartup=true` while there is a single instance.
5. Open `https://<backend>/health`. It should answer `{"status":"ok"}`.
6. In Vercel, import the repository, choose `Project Frontend` as the root directory and set the variables from `.env.example`.
7. Sign in to the website, then flash the boards with the backend's address and keys.

The GitHub Pages workflow was removed. Pages can only host static files, so it cannot protect the backend key or require a sign-in.

## .NET version

The backend targets .NET 6, the version the project already used and the only SDK installed on the development PC. Microsoft ended support for .NET 6 in November 2024, so it no longer gets security fixes. Plan an upgrade to a supported long-term release once the MySQL provider (Pomelo) supports it. It was not changed here because it is a major upgrade that needs your approval.
