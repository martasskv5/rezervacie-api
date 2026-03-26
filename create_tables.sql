-- Create all necessary tables for ASP.NET Identity and the application

-- AspNetRoles table
CREATE TABLE IF NOT EXISTS "AspNetRoles" (
    "Id" text NOT NULL PRIMARY KEY,
    "Name" character varying(256),
    "NormalizedName" character varying(256) UNIQUE,
    "ConcurrencyStamp" text
);

-- AspNetUsers table
CREATE TABLE IF NOT EXISTS "AspNetUsers" (
    "Id" text NOT NULL PRIMARY KEY,
    "Name" text,
    "UserName" character varying(256) UNIQUE,
    "NormalizedUserName" character varying(256) UNIQUE,
    "Email" character varying(256),
    "NormalizedEmail" character varying(256),
    "EmailConfirmed" boolean NOT NULL,
    "PasswordHash" text,
    "SecurityStamp" text,
    "ConcurrencyStamp" text,
    "PhoneNumber" text,
    "PhoneNumberConfirmed" boolean NOT NULL,
    "TwoFactorEnabled" boolean NOT NULL,
    "TwoFactorSecretKey" text,
    "LockoutEnd" timestamp with time zone,
    "LockoutEnabled" boolean NOT NULL,
    "AccessFailedCount" integer NOT NULL
);

-- Create indexes for AspNetUsers
CREATE INDEX IF NOT EXISTS "EmailIndex" ON "AspNetUsers"("NormalizedEmail");
CREATE UNIQUE INDEX IF NOT EXISTS "UserNameIndex" ON "AspNetUsers"("NormalizedUserName");

-- Add TwoFactorSecretKey column to existing databases (idempotent)
ALTER TABLE "AspNetUsers"
    ADD COLUMN IF NOT EXISTS "TwoFactorSecretKey" text;

-- AspNetRoleClaims table
CREATE TABLE IF NOT EXISTS "AspNetRoleClaims" (
    "Id" serial PRIMARY KEY,
    "RoleId" text NOT NULL REFERENCES "AspNetRoles"("Id") ON DELETE CASCADE,
    "ClaimType" text,
    "ClaimValue" text
);

-- Create index for AspNetRoleClaims
CREATE INDEX IF NOT EXISTS "IX_AspNetRoleClaims_RoleId" ON "AspNetRoleClaims"("RoleId");

-- AspNetUserClaims table
CREATE TABLE IF NOT EXISTS "AspNetUserClaims" (
    "Id" serial PRIMARY KEY,
    "UserId" text NOT NULL REFERENCES "AspNetUsers"("Id") ON DELETE CASCADE,
    "ClaimType" text,
    "ClaimValue" text
);

-- Create index for AspNetUserClaims
CREATE INDEX IF NOT EXISTS "IX_AspNetUserClaims_UserId" ON "AspNetUserClaims"("UserId");

-- AspNetUserLogins table
CREATE TABLE IF NOT EXISTS "AspNetUserLogins" (
    "LoginProvider" text NOT NULL,
    "ProviderKey" text NOT NULL,
    "ProviderDisplayName" text,
    "UserId" text NOT NULL REFERENCES "AspNetUsers"("Id") ON DELETE CASCADE,
    PRIMARY KEY ("LoginProvider", "ProviderKey")
);

-- Create index for AspNetUserLogins
CREATE INDEX IF NOT EXISTS "IX_AspNetUserLogins_UserId" ON "AspNetUserLogins"("UserId");

-- AspNetUserRoles table
CREATE TABLE IF NOT EXISTS "AspNetUserRoles" (
    "UserId" text NOT NULL REFERENCES "AspNetUsers"("Id") ON DELETE CASCADE,
    "RoleId" text NOT NULL REFERENCES "AspNetRoles"("Id") ON DELETE CASCADE,
    PRIMARY KEY ("UserId", "RoleId")
);

-- Create index for AspNetUserRoles
CREATE INDEX IF NOT EXISTS "IX_AspNetUserRoles_RoleId" ON "AspNetUserRoles"("RoleId");

-- AspNetUserTokens table
CREATE TABLE IF NOT EXISTS "AspNetUserTokens" (
    "UserId" text NOT NULL REFERENCES "AspNetUsers"("Id") ON DELETE CASCADE,
    "LoginProvider" text NOT NULL,
    "Name" text NOT NULL,
    "Value" text,
    PRIMARY KEY ("UserId", "LoginProvider", "Name")
);

-- TokenInfos table (application-specific)
CREATE TABLE IF NOT EXISTS "TokenInfos" (
    "Id" serial PRIMARY KEY,
    "Username" character varying(30) NOT NULL,
    "RefreshToken" character varying(200) NOT NULL,
    "ExpiredAt" timestamp without time zone NOT NULL
);

-- Ensure TokenInfos has correct columns even if table already existed
ALTER TABLE "TokenInfos"
    ADD COLUMN IF NOT EXISTS "Username" character varying(30) NOT NULL DEFAULT '';
ALTER TABLE "TokenInfos"
    ADD COLUMN IF NOT EXISTS "ExpiredAt" timestamp without time zone NOT NULL DEFAULT now();
ALTER TABLE "TokenInfos"
    ALTER COLUMN "Username" DROP DEFAULT;
ALTER TABLE "TokenInfos"
    ALTER COLUMN "ExpiredAt" DROP DEFAULT;
ALTER TABLE "TokenInfos"
    DROP COLUMN IF EXISTS "UserId";
ALTER TABLE "TokenInfos"
    DROP COLUMN IF EXISTS "RefreshTokenExpiryTime";

-- Index for fast lookups by Username
CREATE INDEX IF NOT EXISTS "IX_TokenInfos_Username" ON "TokenInfos"("Username");

-- Create index for RoleNameIndex
CREATE UNIQUE INDEX IF NOT EXISTS "RoleNameIndex" ON "AspNetRoles"("NormalizedName");
