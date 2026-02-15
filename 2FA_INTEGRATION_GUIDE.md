# Two-Factor Authentication (2FA) Integration Guide

## Current API Setup

Your API is configured with:
- **Email Confirmation:** Required before login (`RequireConfirmedEmail = true`)
- **2FA:** Optional (user triggered, not mandatory)
- **2FA Setup:** Only accessible after login (`[Authorize]`)

### Current Flow
```
Register → Confirm Email → Login → (Optional) Setup 2FA
```

---

## Recommended Implementation: "Prompt After First Login"

This approach provides the best user experience while maintaining security:

```
1. User registers with email & password
2. User confirms email via link
3. User logs in successfully → Returns JWT
4. Frontend checks 2FA status
5. If NOT 2FA enabled:
   → Redirect to 2FA setup page
   → Prompt user to scan QR code
6. User verifies code → 2FA enabled
7. On next login: 2FA code required

Benefits:
✓ Lower friction - users see dashboard benefits first
✓ Can explain 2FA benefits after login
✓ Complex onboarding doesn't block new users
✓ Still secure - 2FA enforced from second login
```

---

## API Endpoints

### 1. Custom Login Endpoint (NEW - Use This Instead of Built-in /login)
**Endpoint:** `POST /auth/login`  
**Authentication:** Not required  
**Purpose:** Login with optional 2FA code  

**Request (Without 2FA):**
```json
{
  "email": "user@example.com",
  "password": "password123"
}
```

**Request (With 2FA):**
```json
{
  "email": "user@example.com",
  "password": "password123",
  "twoFactorCode": "123456"
}
```

**Response (Success - 2FA Not Enabled):**
```json
{
  "message": "Login successful",
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "email": "user@example.com",
  "name": "John Doe",
  "twoFactorEnabled": false,
  "expiresIn": 900
}
```

**Response (2FA Code Required):**
```json
{
  "message": "Two-factor code required",
  "requiresTwoFactor": true,
  "email": "user@example.com"
}
```
Status: `401 Unauthorized`

**Response (Invalid 2FA Code):**
```json
{
  "message": "Invalid two-factor code"
}
```
Status: `401 Unauthorized`

### 2. Setup 2FA
**Endpoint:** `GET /auth/2fa/setup`  
**Authentication:** Required (Bearer token)  
**Response:**
```json
{
  "secretKey": "JBSWY3DPEBLW64TMMQQQ===",
  "qrCodeUri": "otpauth://totp/Rezervacie:user@example.com?secret=JBSWY3DPEBLW64TMMQQQ===&issuer=Rezervacie",
  "qrCodeBase64": "data:image/png;base64,iVBORw0KGgoAAAANS...",
  "message": "Scan the QR code with your authenticator app, then verify with the 6-digit code"
}
```

### 2. Check 2FA Status (NEW)
**Endpoint:** `GET /auth/2fa/status`  
**Authentication:** Required (Bearer token)  
**Purpose:** Check if user has 2FA enabled (useful after first login)  
**Response:**
```json
{
  "twoFactorEnabled": false,
  "requiresSetup": true,
  "message": "Two-factor authentication not yet set up"
}
```

### 3. Validate & Enable 2FA
**Endpoint:** `POST /auth/2fa/validate`  
**Authentication:** Required (Bearer token)  
**Request Body:**
```json
{
  "secretKey": "JBSWY3DPEBLW64TMMQQQ===",
  "code": "123456"
}
```
**Response (Success):**
```json
{
  "message": "Two-factor authentication enabled successfully!",
  "twoFactorEnabled": true
}
```

### 4. Disable 2FA
**Endpoint:** `POST /auth/2fa/disable`  
**Authentication:** Required (Bearer token)  
**Response:**
```json
{
  "message": "Two-factor authentication disabled",
  "twoFactorEnabled": false
}
```

## Complete 2FA Flow - "Prompt After First Login"

### Step 1: Registration & Email Confirmation
```
User registers → POST /register
  ↓
Backend sends confirmation email
  ↓
User clicks confirmation link
  ↓
EmailConfirmed = true
```

### Step 2: Initial Login (Without 2FA)
```
User logs in → POST /auth/login
{
  "email": "user@example.com",
  "password": "password123"
}
  ↓
Email confirmed? → Yes ✓
Password valid? → Yes ✓
TwoFactorEnabled? → No ✗
  ↓
Backend returns 200 OK: JWT token
Frontend receives: LOGIN SUCCESS (2FA not enabled)
```

### Step 3: Frontend Checks 2FA Status
```
After login, frontend calls: GET /auth/2fa/status [with JWT]
  ↓
Response: { twoFactorEnabled: false, requiresSetup: true }
  ↓
Frontend redirects to: "Setup Two-Factor Authentication" page
```

### Step 4: User Initiates 2FA Setup
```
Frontend displays button: "Set Up 2FA Now"
User clicks → Frontend calls: GET /auth/2fa/setup [with JWT]
  ↓
Backend returns: { secretKey, qrCodeBase64, message }
Frontend displays: QR code image
```

### Step 5: User Scans QR Code
```
User opens authenticator app (Google Authenticator, Authy, etc.)
User scans QR code
  ↓
Authenticator generates 6-digit code automatically
```

### Step 6: User Verifies Code
```
User enters 6-digit code from their app
Frontend calls: POST /auth/2fa/validate [with JWT]
{
  "secretKey": "JBSWY3DPEBLW64TMMQQQ===",
  "code": "123456"
}
  ↓
Backend validates code
If valid:
  - Saves secretKey to user.TwoFactorSecretKey
  - Sets user.TwoFactorEnabled = true
  - Returns: { twoFactorEnabled: true }
If invalid:
  - Returns: 400 Bad Request error
```

### Step 7: Subsequent Logins (With 2FA Required)
```
User logs in (after 2FA is enabled) → POST /auth/login
{
  "email": "user@example.com",
  "password": "password123"
}
  ↓
Backend finds: user.TwoFactorEnabled = true
Email confirmed? → Yes ✓
Password valid? → Yes ✓
  ↓
NO twoFactorCode provided
  ↓
Returns: 401 Unauthorized
{
  "message": "Two-factor code required",
  "requiresTwoFactor": true,
  "email": "user@example.com"
}
  ↓
Frontend shows: "Enter 6-digit code from your authenticator app"
User enters code → POST /auth/login
{
  "email": "user@example.com",
  "password": "password123",
  "twoFactorCode": "123456"
}
  ↓
Backend validates TOTP code against stored user.TwoFactorSecretKey
If valid:
  - Returns 200 OK: JWT token (user logged in)
If invalid:
  - Returns 401 Unauthorized: "Invalid two-factor code"
```

## Important Points

### When is Validation Needed?
- **Once during setup** - To confirm user has set up authenticator correctly
- **Every login** - The 2FA code is validated against the stored secret each time user logs in (after 2FA is enabled)

### Secret Key Storage
- **Setup:** Temporary (not stored until validated)
- **After Validation:** Encrypted and stored in `ApplicationUser.TwoFactorSecretKey`
- **Database:** Stored in `AspNetUsers.TwoFactorSecretKey` column

### Why "Prompt After First Login" is Better
```
✓ Lower dropout rate - users see value before setting up complex auth
✓ Better UX - explains 2FA benefits after they have dashboard access
✓ Still secure - 2FA enforced from second login onwards
✓ Optional for power users - can skip if they prefer
✓ Reduces onboarding friction - one less barrier to entry
```

### User Journey Timeline
```
Day 1:
  8:00 AM → Register → Confirm Email → Login
  8:05 AM → Redirected to 2FA setup → Scans QR code → Verifies
  8:10 AM → 2FA enabled ✓ → Can see dashboard

Day 2+:
  9:00 AM → Login → Prompted for 2FA code → Enters from authenticator → Dashboard
```

## Frontend Implementation

### Login Component - Check 2FA Status After Login
```typescript
import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';

@Component({
  selector: 'app-login',
  template: `
    <form (ngSubmit)="login()">
      <input placeholder="Email" [(ngModel)]="email" name="email">
      <input type="password" placeholder="Password" [(ngModel)]="password" name="password">
      
      @if (show2FAInput()) {
        <input placeholder="000000" 
               type="text"
               maxlength="6"
               [(ngModel)]="twoFactorCode"
               name="twoFactorCode"
               (keyup.enter)="login()">
        <p>{{ requiresTwoFA }}</p>
      }
      
      <button type="submit" [disabled]="loading()">
        {{ show2FAInput() ? 'Verify 2FA' : 'Login' }}
      </button>
      
      @if (error()) {
        <p class="error">{{ error() }}</p>
      }
    </form>
  `
})
export class LoginComponent {
  private http = inject(HttpClient);
  private router = inject(Router);
  
  protected email = '';
  protected password = '';
  protected twoFactorCode = '';
  protected loading = signal(false);
  protected error = signal('');
  protected show2FAInput = signal(false);
  protected requiresTwoFA = '';

  async login() {
    this.loading.set(true);
    this.error.set('');
    
    try {
      // Call custom login endpoint with 2FA code if needed
      const response = await fetch('/auth/login', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          email: this.email,
          password: this.password,
          twoFactorCode: this.twoFactorCode || undefined
        })
      });
      
      if (response.ok) {
        const data = await response.json();
        // Save token
        localStorage.setItem('accessToken', data.accessToken);
        
        // Check 2FA status
        this.checkTwoFactorStatus(data.accessToken);
      } else if (response.status === 401) {
        const data = await response.json();
        
        // Check if 2FA code is required
        if (data.requiresTwoFactor) {
          this.show2FAInput.set(true);
          this.requiresTwoFA = data.message;
          this.twoFactorCode = ''; // Clear previous entry
        } else {
          // Invalid 2FA code
          this.error.set(data.message || 'Login failed');
        }
      } else {
        const data = await response.json();
        this.error.set(data.message || 'Login failed');
      }
    } catch (error) {
      this.error.set('Network error. Please try again.');
      console.error('Login error:', error);
    } finally {
      this.loading.set(false);
    }
  }

  private checkTwoFactorStatus(token: string) {
    this.http.get('/auth/2fa/status', {
      headers: { Authorization: `Bearer ${token}` }
    }).subscribe({
      next: (response: any) => {
        if (response.requiresSetup) {
          // Redirect to 2FA setup
          this.router.navigate(['/setup-2fa']);
        } else {
          // Already has 2FA setup, go to dashboard
          this.router.navigate(['/dashboard']);
        }
      },
      error: () => {
        // If check fails, still go to dashboard
        this.router.navigate(['/dashboard']);
      }
    });
  }
}
```

### 2FA Setup Component (Shown After First Login)
```typescript
import { Component, inject, signal, ChangeDetectionStrategy } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { NbCardModule, NbButtonModule, NbSpinnerModule, NbInputModule } from '@nebular/theme';

@Component({
  selector: 'app-2fa-setup',
  template: `
    <nb-card>
      <nb-card-header>Secure Your Account with Two-Factor Authentication</nb-card-header>
      
      <nb-card-body>
        @if (loading()) {
          <nb-spinner></nb-spinner>
          <p>Generating setup code...</p>
        } @else if (setupData()) {
          <div class="setup-step">
            <h3>Step 1: Scan QR Code</h3>
            <p>Use Google Authenticator, Microsoft Authenticator, or Authy</p>
            <img [src]="setupData().qrCodeBase64" alt="QR Code">
            
            <p>Can't scan? Enter manually:</p>
            <code>{{ setupData().secretKey }}</code>
          </div>
          
          <div class="setup-step">
            <h3>Step 2: Verify Code</h3>
            <p>Enter the 6-digit code from your authenticator app</p>
            <input nbInput 
                   placeholder="000000" 
                   type="text"
                   maxlength="6"
                   [value]="verificationCode()"
                   (input)="verificationCode.set($any($event.target).value)">
            
            <button nbButton 
                    status="primary" 
                    (click)="validateCode()"
                    [disabled]="verificationCode().length !== 6">
              Verify & Enable 2FA
            </button>
            
            <button nbButton status="basic" (click)="skipSetup()">
              Skip for Now
            </button>
          </div>
        }
      </nb-card-body>
    </nb-card>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [NbCardModule, NbButtonModule, NbSpinnerModule, NbInputModule]
})
export class TwoFactorSetupComponent {
  private http = inject(HttpClient);
  private router = inject(Router);
  
  protected setupData = signal(null);
  protected verificationCode = signal('');
  protected loading = signal(false);

  ngOnInit() {
    this.initiate2FA();
  }

  private initiate2FA() {
    this.loading.set(true);
    const token = localStorage.getItem('accessToken');
    
    this.http.get('/auth/2fa/setup', {
      headers: { Authorization: `Bearer ${token}` }
    }).subscribe({
      next: (data) => this.setupData.set(data as any),
      error: (err) => {
        console.error('2FA setup failed:', err);
        alert('Failed to set up 2FA. You can do this later.');
        this.router.navigate(['/dashboard']);
      },
      complete: () => this.loading.set(false),
    });
  }

  validateCode() {
    const { secretKey } = this.setupData() as any;
    const token = localStorage.getItem('accessToken');
    
    this.http.post('/auth/2fa/validate', 
      {
        secretKey,
        code: this.verificationCode()
      },
      { headers: { Authorization: `Bearer ${token}` } }
    ).subscribe({
      next: () => {
        alert('✓ Two-Factor Authentication enabled successfully!');
        this.router.navigate(['/dashboard']);
      },
      error: () => {
        alert('✗ Invalid code. Please try again.');
        this.verificationCode.set('');
      }
    });
  }

  skipSetup() {
    if (confirm('You can set up 2FA later in your account settings.\n\nContinue without 2FA?')) {
      this.router.navigate(['/dashboard']);
    }
  }
}
```

### Login with 2FA Required
```typescript
// After user has 2FA enabled, they need to provide code on login
async loginWith2FA(email: string, password: string, twoFactorCode: string) {
  try {
    // Use the custom /auth/login endpoint with twoFactorCode
    const response = await fetch('/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        email,
        password,
        twoFactorCode
      })
    });
    
    if (response.ok) {
      const data = await response.json();
      localStorage.setItem('accessToken', data.accessToken);
      this.router.navigate(['/dashboard']);
    } else if (response.status === 401) {
      const data = await response.json();
      alert(data.message || 'Invalid 2FA code');
    }
  } catch (error) {
    console.error('Login with 2FA failed:', error);
  }
}
```

### Key Points for Frontend
1. **First Login:** Call `POST /auth/login` with just email & password
2. **If 2FA Required:** Response will be `401 Unauthorized` with `requiresTwoFactor: true`
3. **User Enters Code:** Call `POST /auth/login` again with `twoFactorCode` field
4. **After Login:** Check 2FA status with `GET /auth/2fa/status` to see if setup is needed

## Security Best Practices

⚠️ **Important Security Considerations:**

1. **HTTPS Only** - Always use HTTPS in production
2. **Secret Key Encryption** - Consider encrypting the stored secret key at rest
3. **Rate Limiting** - Limit login attempts to prevent brute force
4. **Recovery Codes** - Consider implementing backup/recovery codes (optional but recommended)
5. **Session Management** - Ensure proper session timeout after 2FA
6. **Audit Logging** - Log 2FA setup/disable/login attempts

## What Frontend Needs to Implement

To use this "prompt after login" flow, your Angular portal needs:

### 1. Custom Login Handler
- Use the **`POST /auth/login`** endpoint (NOT the built-in `/login`)
- First attempt: Send email + password
- If response is `401 Unauthorized` with `requiresTwoFactor: true`:
  - Show 2FA input field
  - User enters 6-digit code
  - Retry: Send email + password + twoFactorCode
- If successful: Save JWT token

### 2. After Login - Check 2FA Status
- Call: `GET /auth/2fa/status` with JWT token
- If response is `{ requiresSetup: true }`:
  - Redirect to 2FA setup page
  - Do NOT allow access to dashboard/other pages yet
- If response is `{ requiresSetup: false }`:
  - User already has 2FA set up
  - Redirect to dashboard

### 3. 2FA Setup Route
- New route: `/setup-2fa` (or similar)
- Only accessible if user has valid JWT token
- Display QR code and verification form
- Allow "Skip for Now" button (optional)
- On successful setup, redirect to dashboard

### 4. Optional: Account Settings
- Allow user to disable 2FA later: `POST /auth/2fa/disable`
- Show 2FA status: `GET /auth/2fa/status`
- Allow re-setup: `GET /auth/2fa/setup` → `POST /auth/2fa/validate`

### 5. Important: Use Custom /auth/login NOT Built-in /login
The built-in `/login` endpoint does NOT support our custom TOTP validation.  
**Always use:** `POST /auth/login`

## Troubleshooting

### "Invalid verification code"
- Ensure device clock is synchronized (authenticator apps use time-based codes)
- Wait 30 seconds for code to rotate if entered at boundary
- Verify secret key wasn't copied incorrectly

### "2FA code still required on second attempt"
- Check that secret was saved to database
- Verify `TwoFactorEnabled` flag is set to true
- Check database column `TwoFactorSecretKey` has value

## Query to Check User 2FA Status
```sql
SELECT 
  "Id", 
  "Email", 
  "TwoFactorEnabled", 
  "TwoFactorSecretKey" IS NOT NULL as HasSecretKey
FROM "AspNetUsers"
WHERE "Email" = 'user@example.com';
```
