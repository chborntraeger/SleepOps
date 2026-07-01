# SleepOps

SleepOps is a tiny, overly professional booking portal for private family overnight stays. It provides email/password login, role-based access, an Accommodation Request form, SQLite persistence, user management and an Operations Console for approving, rejecting or deleting requests.

## Requirements

- .NET 10 SDK

## Run

```bash
dotnet run
```

Then open the URL printed by .NET, for example `http://localhost:5387`.

## Docker

Copy `.env.example` to `.env` and adjust the values:

```bash
cp .env.example .env
docker compose pull
docker compose up -d
```

The compose setup uses the image published by GitHub Actions and does not build locally. It stores the SQLite database in the named volume `sleepops-data` at `/data/sleepops.db` inside the container. `.env` and local SQLite database files are ignored by git.

Check runtime health:

```bash
docker compose ps
docker compose logs --tail=100 sleepops
curl http://localhost:5387/health
```

Update on the server:

```bash
docker compose pull
docker compose up -d
docker image prune -f
```

Back up the SQLite database volume before risky updates:

```bash
docker compose exec sleepops cp /data/sleepops.db /data/sleepops.backup.db
docker cp sleepops:/data/sleepops.backup.db ./sleepops.backup.db
```

Restore a backup by stopping the app, copying the backup into the container volume path and starting again.

The GitHub Actions workflow publishes images to GitHub Container Registry:

```text
ghcr.io/<owner>/<repository>
```

Use the published image with compose by setting `SLEEPOPS_IMAGE`, for example:

```bash
SLEEPOPS_IMAGE=ghcr.io/<owner>/<repository>:latest
```

## Configuration

The default admin and mail settings are configured in `appsettings.json`:

```json
"SleepOps": {
  "DatabasePath": "sleepops.db"
},
"DefaultAdmin": {
  "Email": "admin@sleepops.local",
  "Password": ""
},
"Mail": {
  "Host": "",
  "Port": 587,
  "SmtpSecurity": "StartTlsWhenAvailable",
  "Username": "",
  "Password": "",
  "SenderEmail": "sleepops@localhost",
  "SenderName": "SleepOps",
  "PortalUrl": "http://localhost:5387"
}
```

The default admin is created automatically on startup if no user with that email exists. In Production, `DefaultAdmin__Password` must be set through environment configuration and must not use the sample values from the repository. SleepOps fails fast if this is missing or too short.

For Docker, set the password in `.env`:

```bash
DEFAULT_ADMIN_PASSWORD=<a-long-random-password>
```

If `Mail:Host` is empty, SleepOps writes outgoing emails to the development log. Once SMTP is configured, new-user, password-reset and admin approval notification emails are sent through SMTP as HTML plus plaintext fallback. `Mail:SmtpSecurity` accepts `None`, `StartTlsWhenAvailable`, `StartTls` and `SslOnConnect`; for Docker set `MAIL_SMTP_SECURITY=StartTlsWhenAvailable`. Passwords are only emailed during creation/admin reset; the database stores PBKDF2 password hashes and password-reset tokens are stored hashed.

Users created by an admin must change their temporary password after first login. Users can also request a password reset link from `/forgotpassword`.

When a new Accommodation Request is submitted, every admin user receives an email with the submitted dates, Guest Capacity, Breakfast Provisioning, notes and a link to the Operations Console.

SleepOps detects overlapping non-rejected Accommodation Requests. Conflicting requests are still accepted for manual approval but are marked in lists, calendars and admin notification emails.

The app exposes a public `/health` endpoint for container and reverse-proxy checks.

For Docker or other hosted environments, set the public portal link with an environment variable:

```bash
Mail__PortalUrl=https://sleepops.example.test
```

## Database

SleepOps creates a local SQLite database at `sleepops.db` on startup. Each Accommodation Request stores:

- ID
- arrival date
- departure date
- guest count
- Breakfast Provisioning flag
- optional comment
- status
- creation date

Users are stored in the same database with email address, role, creation date and password hash.

NuGet currently reports a vulnerability advisory for the latest available `SQLitePCLRaw.lib.e_sqlite3` transitive dependency used by `Microsoft.Data.Sqlite`. Recheck package updates before using SleepOps beyond local private fun.

## Pages

- `/login` - Guest Credentials screen
- `/forgotpassword` - password reset request
- `/resetpassword` - token-based password reset
- `/changepassword` - authenticated password change
- `/booking` - Accommodation Request form
- `/confirmation` - request summary
- `/myrequests` - personal request and status overview
- `/ops` - Operations Console
- `/users` - admin-only user management

`/ops` and `/myrequests` include a month-by-month calendar view with previous, today and next navigation.

## Possible Future Features

- Email confirmation
- iCal export
- Calendar view with occupied days
- Invite links with forced password change
- PDF confirmations
- Automatic rejection on overlapping requests
- Breakfast statistics
