---
description: Launch and verify GrandNode2 locally (start-dev.ps1 + health check)
---

# Run GrandNode2 Locally

## Prerequisites
- Podman installed and running (for MongoDB)
- Node.js installed (for Vue dev server, optional)
- App runs at **https://localhost:5001**
- Credentials: `admin@grandnode.com` / `Admin1234!` (stored in `.env`)

## Start the app

```powershell
# Full start (MongoDB + Vue + .NET)
.\start-dev.ps1

# Skip Vue dev server (frontend already built)
.\start-dev.ps1 -SkipVue

# Skip MongoDB (already running)
.\start-dev.ps1 -SkipMongo
```

Launch in a new window so the terminal stays free:

```powershell
Start-Process powershell -ArgumentList "-NoExit", "-Command", ".\start-dev.ps1 -SkipVue" -WindowStyle Normal
```

## Stop the app

```powershell
Get-Process -Name "dotnet" -ErrorAction SilentlyContinue | Stop-Process -Force -Confirm:$false
```

## Wait until ready

```bash
until curl -sk -o /dev/null -w "%{http_code}" https://localhost:5001/ | grep -qE "^[23]"; do sleep 3; done && echo "UP"
```

Typical startup time: **30–60 seconds**.

## First-time setup (module DLLs)

Run once after cloning, or after changing any Module project:

```bash
for mod in Grand.Module.Installer Grand.Module.Migration Grand.Module.ScheduledTasks; do
  dotnet publish src/Modules/$mod/$mod.csproj -c Debug \
    -o src/Web/Grand.Web/Modules/$mod --no-self-contained
done
```

Without this step, the app redirects to `/install` in a loop (installer module not found).

## Smoke test

```bash
# Storefront
curl -sk -o /dev/null -w "%{http_code}" https://localhost:5001/

# Admin panel (expect 200 or redirect to login)
curl -sk -o /dev/null -w "%{http_code}" https://localhost:5001/admin
```

Both should return `200` or `302`.

## Notes
- MongoDB runs via Podman on `localhost:27017`
- Vue dev server runs on a separate port; the .NET app proxies static assets
- The `.env` file (gitignored) holds login credentials — never commit it
