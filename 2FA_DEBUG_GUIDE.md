# 2FA Login Debugging Guide

## Recent Fixes Applied

### 1. **JWT Bearer Authentication** (CRITICAL)
- **Issue**: JWT Bearer authentication was completely commented out in `Program.cs`
- **Fix**: Re-enabled JWT Bearer authentication with proper token validation
- **Impact**: All endpoints with `[Authorize]` attribute now work correctly

### 2. **MFA Configuration**
- **Issue**: `appsettings.json` had `"Digits": 20` which was being used for TOTP key generation
- **Fix**: Changed to `"Digits": 6` (correct for 6-digit OTP codes)
- **Impact**: TOTP validation now works with authenticator apps

### 3. **TOTP Key Generation**
- **Issue**: Using configuration value instead of fixed size for key generation
- **Fix**: Now uses fixed 160-bit keys (RFC 4226 standard)
- **Impact**: Better compatibility with Google Authenticator and Authy

### 4. **Comprehensive Logging**
Added detailed logging throughout the 2FA flow:
- Login endpoint logs all validation steps
- TokenService logs token generation
- TwoFactorAuthenticationService logs TOTP validation with window tolerance

## How to Debug 2FA Login Issues

### Step 1: Check Server Logs
Run your API server and watch the console for log messages:

```powershell
# From the api directory
dotnet run
```

When you test login with 2FA, you should see logs like:
```
info: Rezervacie.Api.Controllers.AuthController[0]
      Login attempt for email: user@example.com, has 2FA code: True
info: Rezervacie.Api.Controllers.AuthController[0]
      Found user 12345678: EmailConfirmed=True, TwoFactorEnabled=True, Has2FASecret=True
info: Rezervacie.Api.Controllers.AuthController[0]
      Password validated for user: user@example.com
info: Rezervacie.Api.Services.TwoFactorAuthenticationService[0]
      Validating TOTP code. Code length: 6, SecretKey length: 32
info: Rezervacie.Api.Services.TwoFactorAuthenticationService[0]
      TOTP validation result: True, Window: 0
info: Rezervacie.Api.Controllers.AuthController[0]
      Creating JWT token for user 12345678 (user@example.com) with claims: NameIdentifier=12345678
info: Rezervacie.Api.Controllers.AuthController[0]
      JWT token generated successfully for user user@example.com. Token length: 1234
info: Rezervacie.Api.Controllers.AuthController[0]
      Login successful for user user@example.com
```

### Step 2: Test in Swagger

1. **First Login Attempt** (without 2FA code):
   ```json
   {
     "email": "user@example.com",
     "password": "YourPassword123",
     "twoFactorCode": null
   }
   ```
   Expected Response (401):
   ```json
   {
     "message": "Two-factor code required",
     "requiresTwoFactor": true,
     "email": "user@example.com"
   }
   ```

2. **Get 2FA Code**:
   - Open your authenticator app (Google Authenticator, Authy, etc.)
   - Find the "Rezervacie" entry
   - Copy the 6-digit code

3. **Second Login Attempt** (with 2FA code):
   ```json
   {
     "email": "user@example.com",
     "password": "YourPassword123",
     "twoFactorCode": "123456"
   }
   ```
   Expected Response (200):
   ```json
   {
     "message": "Login successful",
     "accessToken": "eyJhbGciOiJIUzI1NiIs...",
     "email": "user@example.com",
     "name": "User Name",
     "twoFactorEnabled": true,
     "expiresIn": 900
   }
   ```

### Step 3: Verify Database State

Check if the user has 2FA properly configured:

```sql
SELECT 
  "Id", 
  "Email", 
  "TwoFactorEnabled", 
  "TwoFactorSecretKey",
  "EmailConfirmed"
FROM "AspNetUsers" 
WHERE "Email" = 'user@example.com';
```

Expected output:
- `TwoFactorEnabled`: `true`
- `TwoFactorSecretKey`: Should have a base32-encoded string (approximately 32 characters)
- `EmailConfirmed`: `true`

### Step 4: Common Issues & Solutions

#### Issue: "Two-factor code required" but user says they didn't set up 2FA
```
Solution: Check TwoFactorEnabled in database - should be false
If true, verify TwoFactorSecretKey exists
```

#### Issue: "Invalid two-factor code"
```
Possible causes:
1. Clock skew - authenticator app time is out of sync
   Solution: Resync device time on authenticator
   
2. Using expired code - codes are only valid for 30 seconds
   Solution: Enter new code before counter changes
   
3. Secret key mismatch
   Solution: Check logs show TOTP validation result
   Enable time window tolerance (already done in code)
```

#### Issue: "JWT token generated successfully" but still getting error
```
Solution: Check token was successfully generated
Verify JWT configuration in appsettings.json:
  - JWT:ValidIssuer matches in Program.cs
  - JWT:ValidAudience matches in Program.cs
  - JWT:Secret is at least 32 characters
```

#### Issue: "User not found" when accessing 2FA endpoints
```
Solution: Ensure you're sending Authorization header
Format: Authorization: Bearer <your_jwt_token>
Token must be valid and not expired (15 minutes lifetime)
```

## Testing Checklist

- [ ] Server starts without errors
- [ ] Logs show detailed information
- [ ] Can register new user
- [ ] Can confirm email
- [ ] Can login without 2FA code (if TwoFactorEnabled=false)
- [ ] Can setup 2FA (GET /auth/2fa/setup returns QR code)
- [ ] Can scan QR code in authenticator app
- [ ] Can validate 2FA code (POST /auth/2fa/validate)
- [ ] TwoFactorEnabled is true in database
- [ ] Login returns 401 with requiresTwoFactor=true when no code is provided
- [ ] Login returns JWT token when valid 2FA code is provided
- [ ] JWT token can be used to access protected endpoints

## Performance Considerations

- **Token Lifetime**: 15 minutes (configured in TokenService)
- **TOTP Validity**: 30 seconds + tolerance (±1 window)
- **Database Queries**: Uses UserManager for efficient lookups
- **Logging Impact**: Enabled by default; disable in production for performance

## Next Steps

1. **Test the flow end-to-end**
2. **Enable frontend integration** in Angular portal
3. **Configure email notifications** for 2FA setup
4. **Implement recovery codes** as optional backup (future enhancement)
5. **Monitor logs** in production for any validation failures

## Configuration Reference

### appsettings.json
```json
{
  "JWT": {
    "ValidAudience": "https://localhost:5000",
    "ValidIssuer": "https://localhost:5000",
    "Secret": "bd20c2fe-e044-4bca-99b1-08b6f00f7478"
  },
  "MFA": {
    "Issuer": "Rezervacie",
    "Digits": 6,
    "Period": 30
  }
}
```

### Program.cs Key Configuration
```csharp
// JWT Bearer Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false; // Development only
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidAudience = builder.Configuration["JWT:ValidAudience"],
        ValidIssuer = builder.Configuration["JWT:ValidIssuer"],
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(builder.Configuration["JWT:Secret"])),
        ClockSkew = TimeSpan.Zero
    };
});
```

---

**Last Updated**: After JWT Bearer authentication re-enabled and TOTP fixes applied
**Status**: Ready for testing
