# EVCharge backend

ASP.NET Core (.NET 10) API with PostgreSQL, for the EVCharge mobile app and, later, the
manager and admin web panel.

## Projects

| Project | What it holds |
|---|---|
| `src/EVCharge.Api` | Controllers, authentication setup, error responses, `Program.cs` |
| `src/EVCharge.Core` | Entities, business rules, request and response types, service interfaces |
| `src/EVCharge.Infrastructure` | EF Core (`AppDbContext`, migrations), service implementations, e-mail |
| `tests/EVCharge.Api.Tests` | Integration tests against a real PostgreSQL in Docker |

## First-time setup

1. **Database.** Create a database and a login that owns only it, as the `postgres` user:

   ```sql
   CREATE ROLE evcharge LOGIN PASSWORD 'choose-a-password';
   CREATE DATABASE evcharge OWNER evcharge ENCODING 'UTF8' TEMPLATE template0;
   REVOKE ALL ON DATABASE evcharge FROM PUBLIC;
   ```

2. **Secrets.** They live in `dotnet user-secrets`, outside the repository:

   ```sh
   cd src/EVCharge.Api
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=evcharge;Username=evcharge;Password=choose-a-password"
   dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 32)"
   ```

   Optional, to get an admin account on first start:

   ```sh
   dotnet user-secrets set "Seed:AdminEmail" "admin@example.com"
   dotnet user-secrets set "Seed:AdminPassword" "a-long-password"
   ```

3. **Tools.** `dotnet tool restore` installs the pinned `dotnet-ef`.

4. **Stations.** Station data comes from [Open Charge Map](https://openchargemap.org). Sign in
   there, register an application under *My Apps*, and store its key:

   ```sh
   dotnet user-secrets set "OpenChargeMap:ApiKey" "your-key"
   ```

   Then import Istanbul's charge points (safe to repeat; it updates instead of duplicating):

   ```sh
   dotnet run --project src/EVCharge.Api -- import-stations
   ```

   An admin can do the same with `POST /api/admin/stations/import/open-charge-map`.
   Prices come from the `Pricing` section of `appsettings.json` until operators set their own.
   Open Charge Map data is CC BY 4.0: apps must show the `attribution` of each station.

## Payments (iyzico)

`Payments:Provider` picks who takes the money: `Iyzico` in Development, `Fake` everywhere else
(tests included: no money moves, and the fake mimics iyzico's sandbox test cards).

The sandbox keys come from the iyzico sandbox panel (Ayarlar › Firma Ayarları) and go to user-secrets:

```cmd
dotnet user-secrets set "Iyzico:ApiKey" "sandbox-..." --project src/EVCharge.Api
dotnet user-secrets set "Iyzico:SecretKey" "sandbox-..." --project src/EVCharge.Api
```

Without them the API refuses to start in Development. Check every payment call against the sandbox with:

```cmd
dotnet run --project src/EVCharge.Api -- check-iyzico
```

How money moves:
- Cards are stored in iyzico's card storage; we keep only its cardUserKey/cardToken, the brand and last 4 digits.
- The 25 ₺ reservation fee is charged when booking and refunded on an early cancellation.
- Starting a charge pre-authorises the most it can cost (full battery × price). Stopping captures the
  real amount (after any campaign discount); a zero amount releases the hold.
- No 3D Secure yet. iyzico requires a buyer identity number, phone and address; placeholders from the
  `Iyzico` section are sent (`BuyerIdentityNumber` etc.).
- Test cards (sandbox): 5528 7900 0000 0008 succeeds, 4111 1111 1111 1129 is declined (insufficient funds).

## Running

```sh
dotnet run --project src/EVCharge.Api --launch-profile http
```

In Development the API applies migrations on start, creates the roles, and serves:

- the API at `http://localhost:5183`
- an interactive reference at `http://localhost:5183/scalar`
- `GET /health`

E-mails (password reset codes) are not sent yet: they are written to the API's console log.

## Migrations

```sh
dotnet ef migrations add <Name> -p src/EVCharge.Infrastructure -s src/EVCharge.Api -o Data/Migrations
```

## Tests

The tests start a throwaway PostgreSQL with Testcontainers, so Docker must be running.

```sh
dotnet test
```

If Windows Smart App Control blocks `EVCharge.Api.dll` ("Uygulama Denetimi ilkesi bu dosyayı
engelledi"), run the tests in a Linux container instead:

```sh
MSYS_NO_PATHCONV=1 docker run --rm \
  -v //var/run/docker.sock:/var/run/docker.sock \
  -v "$(pwd):/src:ro" \
  -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal \
  mcr.microsoft.com/dotnet/sdk:10.0 \
  bash -c 'mkdir /w && cd /src && tar --exclude=./src/*/bin --exclude=./src/*/obj --exclude=./tests/*/bin --exclude=./tests/*/obj -cf - . | (cd /w && tar xf -) && cd /w && dotnet test'
```

## Conventions

- Every endpoint needs a signed-in user unless it is marked `[AllowAnonymous]`.
- Errors are problem responses with a Turkish `title` for the user and a stable `code` for clients,
  e.g. `{ "status": 409, "code": "email_taken", "title": "Bu e-posta adresiyle kayıtlı bir hesap var." }`.
- Access tokens last 15 minutes; refresh tokens last 30 days and are replaced on every use.
  Presenting a replaced refresh token again signs the user out everywhere.
- Roles: `Driver` (every account), `Manager` (tied to one operator through `operator_id`), `Admin`.
- Enums travel as camelCase strings: `type2`, `ccs2`, `chademo`, `public`, `restricted`.
