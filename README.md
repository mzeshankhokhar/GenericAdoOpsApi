# GenericAdoOpsApi

What it does (as you asked):
- Validates JWT AccessToken (same claim style as your UserManagement: `sid` for UserId).
- Optional: if AccessToken is expired and `RefreshToken` header is provided, it validates refresh token from **UserManagement DB** (`Tokens` table), generates new tokens, rewrites request header, and continues.
- Extracts `UserId` at start of the API call and then everything is generic.
- Executes SQL Stored Procedures via **ADO.NET**:
  - Procedure name is built from `operationName` using: `[Schema].[Prefix + operationName + Suffix]`
  - Sends only: `@UserId` and `@JSON` (plus optional `@Compress`)

## Configure
Edit `GenericAdoOpsApi.API/appsettings.json`:

- ConnectionStrings:
  - `AppDb` = database where your API stored procedures live (e.g., digipanV8)
  - `UserManagementDb` = your UserManagement database (has Users, Tokens, Claims, RoleClaims, UserRoles)

- JwtSettings:
  - `Secret` must be the SAME as UserManagement (so the tokens validate)
  - Issuer/Audience can stay as-is (UserManagement does not validate them)

- DbOperation:
  - `Schema`, `ProcedurePrefix`, `ProcedureSuffix` to match your SP naming:
    - operationName = `getUser` => `[api_v2].[sp_getUser_SettleUp]`

## Call
1) Login from your UserManagement app to get AccessToken + RefreshToken.

2) Call any operation:

### Route style
POST /api/v1/ops/getUser
Headers:
- Authorization: Bearer {AccessToken}
- RefreshToken: {RefreshToken}   (optional; only needed when AccessToken expired)

Body (any JSON):
{ "actionmethod": "GetNotes", "parcelid": 123 }

### Generic style
POST /api/v1/execute
Headers same as above
Body:
{
  "operationName": "getUser",
  "payload": { "actionmethod": "GetNotes", "parcelid": 123 }
}

## Output
- If stored procedure returns JSON in `API_Response`, API returns it as `application/json`
- If SP returns COMPRESS(...) bytes, API automatically decompresses and returns JSON.
