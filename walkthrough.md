# ERPSB — Ubuntu 22 Production Deployment Guide

> **Stack:** .NET 8 API · Vanilla HTML/JS Frontend · PostgreSQL 16 · Nginx · systemd
> **VM:** Ubuntu 22.04 LTS (single server — all components on same machine)

---

## Architecture Overview

```
Internet / Browser
        │
        ▼
   [Nginx :80]
   ┌─────────────────────────────────────────────────┐
   │  /          → serve d:\ERPSB-Frontend (static)  │
   │  /api/*     → proxy → localhost:5000 (.NET API) │
   └─────────────────────────────────────────────────┘
        │
        ▼
  [.NET 8 Kestrel :5000]
  ERPSB Backend (systemd service)
        │
        ▼
  [PostgreSQL :5432]
  ERPSB_Catalog  (tenant registry)
  ERPSB_demo     (per-tenant DB)
```

---

## Phase 1 — Server Baseline

SSH into your VM, then run as root or with sudo:

```bash
sudo apt update && sudo apt upgrade -y
sudo apt install -y curl wget git unzip nginx
```

---

## Phase 2 — Install PostgreSQL 16

```bash
# Add PostgreSQL official repo
sudo apt install -y postgresql postgresql-contrib

# Start and enable
sudo systemctl enable --now postgresql

# Verify
sudo systemctl status postgresql
```

### Create databases and user

```bash
sudo -u postgres psql <<'SQL'
-- Create a dedicated app user
CREATE USER erpsb_user WITH PASSWORD 'StrongPassword123!';

-- Catalog DB (tenant registry)
CREATE DATABASE "ERPSB_Catalog" OWNER erpsb_user;

-- First tenant DB (demo)
CREATE DATABASE "ERPSB_demo" OWNER erpsb_user;

-- Grant privileges
GRANT ALL PRIVILEGES ON DATABASE "ERPSB_Catalog" TO erpsb_user;
GRANT ALL PRIVILEGES ON DATABASE "ERPSB_demo"    TO erpsb_user;
SQL
```

> [!IMPORTANT]
> Replace `StrongPassword123!` with a real secure password. You'll use it in `appsettings.Production.json`.

---

## Phase 3 — Install .NET 8 Runtime

```bash
# Microsoft package feed
wget https://packages.microsoft.com/config/ubuntu/22.04/packages-microsoft-prod.deb -O packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
rm packages-microsoft-prod.deb

sudo apt update
sudo apt install -y aspnetcore-runtime-8.0

# Verify
dotnet --version   # should print 8.x.x
```

---

## Phase 4 — Build & Publish Backend (on your Windows dev machine)

Run this in PowerShell inside `d:\ERPSB`:

```powershell
dotnet publish -c Release -r linux-x64 --self-contained false -o ./publish
```

This creates `d:\ERPSB\publish\` — a folder with the compiled API.

### Transfer to server

Because the `/opt/` directory is restricted, copy the files to your home directory (`~`) first:

```powershell
# Using SCP (replace user@1.2.3.4 with your VM's username and IP)
scp -r d:\ERPSB\publish\ user@1.2.3.4:~/api/
scp -r d:\ERPSB-Frontend\ user@1.2.3.4:~/frontend/
```

Or use WinSCP / FileZilla if you prefer a GUI.

---

## Phase 5 — Production Config on the Server

SSH back in, move the files to `/opt/erpsb`, and create the production appsettings:

```bash
sudo mkdir -p /opt/erpsb
sudo mv ~/api /opt/erpsb/
sudo mv ~/frontend /opt/erpsb/
sudo nano /opt/erpsb/api/appsettings.Production.json
```

Paste this (replace the password):

```json
{
  "Logging": {
    "LogLevel": {
      "Default": "Warning",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*",
  "ConnectionStrings": {
    "CatalogConnection": "Host=localhost;Port=5432;Database=ERPSB_Catalog;Username=erpsb_user;Password=StrongPassword123!"
  }
}
```

```bash
# Set permissions — only the app user should read this
sudo chown -R www-data:www-data /opt/erpsb
sudo chmod 640 /opt/erpsb/api/appsettings.Production.json
```

---

## Phase 6 — Seed the Catalog Database (tenant row)

The app needs at least one `Tenant` row in `ERPSB_Catalog` before it can serve requests.

```bash
sudo -u postgres psql -d "ERPSB_Catalog" <<'SQL'
INSERT INTO "Tenants" ("Id", "Name", "Subdomain", "ConnectionString", "IsActive")
VALUES (
  gen_random_uuid(),
  'Demo Company',
  'demo',
  'Host=localhost;Port=5432;Database=ERPSB_demo;Username=erpsb_user;Password=StrongPassword123!',
  true
);
SQL
```

> [!NOTE]
> Run your EF migrations first (see below) so the `Tenants` table exists before inserting.

### Run EF Core migrations

On your Windows machine, point to the server DB temporarily, OR copy the migration SQL.

The simplest approach — run migrations from inside the server:

```bash
cd /opt/erpsb/api
# Install dotnet-ef tool globally (one-time)
dotnet tool install --global dotnet-ef
export PATH="$PATH:$HOME/.dotnet/tools"

# Apply migrations to catalog DB
dotnet ef database update --connection "Host=localhost;Database=ERPSB_Catalog;Username=erpsb_user;Password=StrongPassword123!" --project ERPSB.csproj

# Apply migrations to tenant DB
dotnet ef database update --connection "Host=localhost;Database=ERPSB_demo;Username=erpsb_user;Password=StrongPassword123!" --project ERPSB.csproj
```

> [!TIP]
> If you haven't created migrations yet, run on Windows first:
> ```powershell
> dotnet ef migrations add InitialCreate
> dotnet ef migrations add TenantSchema --context CatalogDbContext
> ```
> Then re-publish and copy to server.

---

## Phase 7 — systemd Service (keeps API running)

```bash
sudo nano /etc/systemd/system/erpsb-api.service
```

```ini
[Unit]
Description=ERPSB .NET 8 API
After=network.target postgresql.service
Requires=postgresql.service

[Service]
Type=simple
User=www-data
Group=www-data
WorkingDirectory=/opt/erpsb/api
ExecStart=/usr/bin/dotnet /opt/erpsb/api/ERPSB.dll
Restart=always
RestartSec=10

# Environment
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ASPNETCORE_URLS=http://localhost:5000
Environment=DOTNET_PRINT_TELEMETRY_MESSAGE=false

# Hardening
NoNewPrivileges=true
PrivateTmp=true

StandardOutput=journal
StandardError=journal
SyslogIdentifier=erpsb-api

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable erpsb-api
sudo systemctl start erpsb-api

# Verify it's running
sudo systemctl status erpsb-api
sudo journalctl -u erpsb-api -f   # tail live logs
```

---

## Phase 8 — Nginx (Frontend + API Reverse Proxy)

```bash
sudo nano /etc/nginx/sites-available/erpsb
```

```nginx
server {
    listen 80;
    server_name _;          # replace with your domain or IP

    # ── Frontend (static files) ──────────────────────────────
    root /opt/erpsb/frontend;
    index index.html;

    location / {
        try_files $uri $uri/ /index.html;
    }

    # ── API reverse proxy ────────────────────────────────────
    location /api/ {
        proxy_pass         http://localhost:5000;
        proxy_http_version 1.1;
        proxy_set_header   Upgrade           $http_upgrade;
        proxy_set_header   Connection        keep-alive;
        proxy_set_header   Host              $host;
        proxy_set_header   X-Real-IP         $remote_addr;
        proxy_set_header   X-Forwarded-For   $proxy_add_x_forwarded_for;
        proxy_set_header   X-Forwarded-Proto $scheme;
        proxy_cache_bypass $http_upgrade;
    }

    # ── Swagger (dev/staging only — remove in production) ────
    location /swagger {
        proxy_pass http://localhost:5000;
        proxy_http_version 1.1;
        proxy_set_header Host $host;
    }

    # ── Security headers ─────────────────────────────────────
    add_header X-Frame-Options        "SAMEORIGIN"   always;
    add_header X-Content-Type-Options "nosniff"      always;
    add_header Referrer-Policy        "strict-origin" always;

    # ── Gzip compression ─────────────────────────────────────
    gzip on;
    gzip_types text/plain text/css application/javascript application/json;
    gzip_min_length 1024;
}
```

```bash
# Enable site
sudo ln -s /etc/nginx/sites-available/erpsb /etc/nginx/sites-enabled/
sudo rm -f /etc/nginx/sites-enabled/default

# Test config
sudo nginx -t

# Reload
sudo systemctl reload nginx
```

---

## Phase 9 — Update Frontend API_BASE

Because Nginx now proxies `/api/*` to the backend, the frontend should use a **relative URL** instead of `http://localhost:5000`.

Edit `js/app.js` on the server:

```bash
sudo sed -i "s|const API_BASE = 'http://localhost:5000'|const API_BASE = ''|g" \
    /opt/erpsb/frontend/js/app.js
```

This makes all `fetch` calls go to `/api/...` — which Nginx proxies to the .NET API.

---

## Phase 10 — Firewall

```bash
sudo ufw allow OpenSSH
sudo ufw allow 80/tcp
sudo ufw allow 443/tcp   # for future HTTPS
sudo ufw enable
sudo ufw status
```

> [!WARNING]
> Block port 5000 from the public — it should only be accessible via Nginx:
> ```bash
> sudo ufw deny 5000/tcp
> ```

---

## Phase 11 — HTTPS with Let's Encrypt (Optional but Recommended)

If you have a domain name pointing to your VM:

```bash
sudo apt install -y certbot python3-certbot-nginx
sudo certbot --nginx -d yourdomain.com
sudo systemctl reload nginx
```

Certbot auto-renews certificates. Test renewal:

```bash
sudo certbot renew --dry-run
```

---

## Deployment Checklist

| Step | Command / Action | ✓ |
|------|-----------------|---|
| PostgreSQL installed & running | `systemctl status postgresql` | |
| Catalog DB created | `psql -d ERPSB_Catalog` | |
| Demo tenant DB created | `psql -d ERPSB_demo` | |
| EF Migrations applied | `dotnet ef database update` | |
| Tenant row seeded | `SELECT * FROM "Tenants"` | |
| API published & copied | `/opt/erpsb/api/ERPSB.dll` exists | |
| `appsettings.Production.json` created | Check password is correct | |
| systemd service running | `systemctl status erpsb-api` | |
| Frontend files copied | `/opt/erpsb/frontend/index.html` exists | |
| `API_BASE` set to `''` in app.js | `grep API_BASE /opt/erpsb/frontend/js/app.js` | |
| Nginx configured & reloaded | `nginx -t && systemctl reload nginx` | |
| Firewall: port 80 open, 5000 closed | `ufw status` | |
| Browse to `http://YOUR_IP/` | Login page loads | |
| Login with tenant `demo` | Dashboard loads | |

---

## Useful Maintenance Commands

```bash
# View API logs
sudo journalctl -u erpsb-api -n 100 --no-pager

# Restart API after redeploying
sudo systemctl restart erpsb-api

# Reload nginx after config change
sudo systemctl reload nginx

# PostgreSQL shell
sudo -u postgres psql -d ERPSB_Catalog

# Check which process is on port 5000
sudo ss -tlnp | grep 5000
```

---

## Updating the App

```powershell
# Windows: rebuild and publish
dotnet publish -c Release -r linux-x64 --self-contained false -o ./publish

# Transfer new build
scp -r d:\ERPSB\publish\ user@1.2.3.4:/opt/erpsb/api/

# On server: restart
sudo systemctl restart erpsb-api
```
