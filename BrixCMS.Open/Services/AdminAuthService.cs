using BrixCMS.Open.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BrixCMS.Open.Services;

/// <summary>
/// Handles admin authentication: password hashing (PBKDF2),
/// TOTP 2FA (RFC 6238), and session management.
/// </summary>
public class AdminAuthService
{
    /// <summary>
    /// Password that versions before 1.5.2 seeded for the first admin. New sites get a random one
    /// (<see cref="CreateInitialOwner"/>); this stays so older sites still using it are made to change it.
    /// </summary>
    public const string DefaultPassword = "admin123";

    private readonly BrixDbContext _db;

    public AdminAuthService(BrixDbContext db) => _db = db;

    // ─────────────────────────────────────────────────────────────
    //  PASSWORD  (PBKDF2-SHA256, 100k iterations)
    // ─────────────────────────────────────────────────────────────

    public static string HashPassword(string password, out string salt)
    {
        var saltBytes = RandomNumberGenerator.GetBytes(32);
        salt = Convert.ToBase64String(saltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, saltBytes, 100_000, HashAlgorithmName.SHA256, 32);
        return Convert.ToBase64String(hash);
    }

    /// <summary>
    /// Builds the first admin with a random one-time password. It must be replaced at first login.
    /// </summary>
    public static AdminUser CreateInitialOwner(string email, out string password)
    {
        // No look-alike characters (0/O, 1/l/I): this is typed or copied from a console.
        password = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789", 20);
        var hash = HashPassword(password, out var salt);
        return new AdminUser
        {
            Email        = email,
            Name         = "Owner",
            PasswordHash = hash,
            PasswordSalt = salt,
            IsOwner      = true,
            MustChangePassword = true,
            CreatedAt    = DateTime.UtcNow
        };
    }

    /// <summary>Prints the one-time password. This is the only place it is ever shown.</summary>
    public static void LogInitialOwner(ILogger logger, string email, string password)
    {
        // One message, so nothing else is printed between its lines.
        logger.LogWarning("""

            ==========================================================
              YOUR FIRST LOGIN  -  save it now, it is shown only once

              Page:      /admin/manager
              Email:     {Email}
              Password:  {Password}

              You choose your own password when you sign in.
              Lost it?   dotnet run -- --AdminRecoveryPassword NewPassword
            ==========================================================
            """, email, password);
    }

    public static bool VerifyPassword(string password, string hash, string salt)
    {
        try
        {
            var saltBytes  = Convert.FromBase64String(salt);
            var hashBytes  = Rfc2898DeriveBytes.Pbkdf2(password, saltBytes, 100_000, HashAlgorithmName.SHA256, 32);
            return CryptographicOperations.FixedTimeEquals(
                Convert.FromBase64String(hash),
                hashBytes);
        }
        catch { return false; }
    }

    // ─────────────────────────────────────────────────────────────
    //  TOTP  (RFC 6238 — compatible with Google Authenticator)
    // ─────────────────────────────────────────────────────────────

    /// <summary>Generates a new Base32 secret for the admin.</summary>
    public static string GenerateTotpSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        return Base32Encode(bytes);
    }

    /// <summary>Returns the otpauth:// URL to display as a QR code.</summary>
    public static string GetOtpAuthUrl(string secret, string email, string issuer = "BrixCMS")
    {
        var encodedIssuer = Uri.EscapeDataString(issuer);
        var encodedEmail  = Uri.EscapeDataString(email);
        return $"otpauth://totp/{encodedIssuer}:{encodedEmail}?secret={secret}&issuer={encodedIssuer}&algorithm=SHA1&digits=6&period=30";
    }

    /// </summary>/// <summary>Verifies a TOTP code (±1 tolerance window).</summary>
    public static bool VerifyTotp(string secret, string code)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length != 6) return false;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        for (long offset = -1; offset <= 1; offset++)
            if (GetTotpCode(secret, now + offset) == code.Trim())
                return true;
        return false;
    }

    private static string GetTotpCode(string secret, long counter)
    {
        var key = Base32Decode(secret);
        var counterBytes = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(counterBytes);
        using var hmac = new HMACSHA1(key);
        var hash   = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0f;
        var otp    = ((hash[offset]     & 0x7f) << 24)
                   | ((hash[offset + 1] & 0xff) << 16)
                   | ((hash[offset + 2] & 0xff) << 8)
                   |  (hash[offset + 3] & 0xff);
        return (otp % 1_000_000).ToString("D6");
    }

    // ─────────────────────────────────────────────────────────────
    //  BASE32  (alphabet RFC 4648)
    // ─────────────────────────────────────────────────────────────

    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    private static string Base32Encode(byte[] data)
    {
        var sb = new StringBuilder();
        int buffer = data[0], next = 1, bitsLeft = 8;
        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer <<= 8;
                    buffer |= data[next++] & 0xff;
                    bitsLeft += 8;
                }
                else
                {
                    int pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }
            int index = 0x1f & (buffer >> (bitsLeft - 5));
            bitsLeft -= 5;
            sb.Append(Base32Alphabet[index]);
        }
        return sb.ToString();
    }

    private static byte[] Base32Decode(string input)
    {
        input = input.ToUpperInvariant().TrimEnd('=');
        var output = new byte[input.Length * 5 / 8];
        int buffer = 0, bitsLeft = 0, idx = 0;
        foreach (char c in input)
        {
            int val = Base32Alphabet.IndexOf(c);
            if (val < 0) continue;
            buffer <<= 5;
            buffer |= val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output[idx++] = (byte)(buffer >> (bitsLeft - 8));
                bitsLeft -= 8;
            }
        }
        return output;
    }

    // ─────────────────────────────────────────────────────────────
    //  CLAIMS  — maps an AdminUser row to the ClaimsPrincipal signed in via HttpContext.SignInAsync
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Claim carrying the AdminUser.SecurityStamp the cookie was issued with. AdminCookieEvents
    /// rejects the cookie once it no longer matches the database row.
    /// </summary>
    public const string SecurityStampClaim = "AdminSecurityStamp";

    /// <summary>Present ("1") while the admin must replace the default/recovery password.</summary>
    public const string MustChangePasswordClaim = "AdminMustChangePassword";

    public static string NewSecurityStamp() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Builds the ClaimsPrincipal issued at login. One "permission" claim is minted per entry in
    /// the AdminUser.Permissions JSON array so PermissionAuthorizationHandler can check them
    /// without re-parsing JSON on every request.
    /// </summary>
    public static ClaimsPrincipal BuildPrincipal(AdminUser admin)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, admin.Id.ToString()),
            new(ClaimTypes.Email, admin.Email),
            new(ClaimTypes.Name, admin.Name),
            new("AdminIsOwner", admin.IsOwner ? "1" : "0"),
            new(ClaimTypes.Role, admin.IsOwner ? "owner" : (admin.Role ?? "admin")),
            new(SecurityStampClaim, admin.SecurityStamp),
        };

        if (admin.MustChangePassword)
            claims.Add(new Claim(MustChangePasswordClaim, "1"));

        foreach (var permission in ParsePermissions(admin.Permissions))
            claims.Add(new Claim("permission", permission));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    /// <summary>
    /// Issues the admin auth cookie. Also used right after a SecurityStamp rotation so the admin
    /// who changed their own password / 2FA keeps this session while every other one is revoked.
    /// Session keeps the email for display purposes only (nav bar, "edited by" trails).
    /// </summary>
    public static async Task SignInAsync(HttpContext http, AdminUser admin)
    {
        http.Session.SetString("AdminEmail", admin.Email);

        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            BuildPrincipal(admin),
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(24) });
    }

    /// <summary>
    /// Gives every admin row created before the SecurityStamp column existed a stamp of its own.
    /// Cookies issued before this carry no stamp claim, so those admins sign in once more.
    /// </summary>
    public static void BackfillSecurityStamps(BrixDbContext db)
    {
        var missing = db.AdminUsers.Where(u => u.SecurityStamp == null || u.SecurityStamp == "").ToList();
        foreach (var admin in missing)
            admin.SecurityStamp = NewSecurityStamp();
        if (missing.Count > 0)
            db.SaveChanges();
    }

    private static IEnumerable<string> ParsePermissions(string? permissionsJson)
    {
        if (string.IsNullOrWhiteSpace(permissionsJson)) yield break;

        string[]? permissions;
        try { permissions = JsonSerializer.Deserialize<string[]>(permissionsJson); }
        catch { yield break; }

        if (permissions == null) yield break;
        foreach (var permission in permissions) yield return permission;
    }

    // ─────────────────────────────────────────────────────────────
    //  DB HELPERS
    // ─────────────────────────────────────────────────────────────

    public AdminUser? GetAdmin() => _db.AdminUsers.FirstOrDefault();

    public async Task<AdminUser?> GetAdminAsync() =>
        await _db.AdminUsers.FirstOrDefaultAsync();

    public async Task<AdminUser?> GetAdminByEmailAsync(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return await _db.AdminUsers.FirstOrDefaultAsync(u =>
            u.Email.ToLower() == normalized);
    }

    public async Task<AdminUser?> GetAdminByIdAsync(int id) =>
        await _db.AdminUsers.FindAsync(id);

    /// <summary>The admin behind the current request, resolved from the auth cookie's id claim.</summary>
    public async Task<AdminUser?> GetCurrentAdminAsync(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? await GetAdminByIdAsync(id)
            : null;

    private static readonly System.ComponentModel.DataAnnotations.EmailAddressAttribute EmailSyntax = new();

    /// <summary>
    /// EmailAddressAttribute alone only checks for a single '@', so a conservative character filter
    /// is added: the address is rendered across the admin UI and used as the TOTP label, and quotes,
    /// brackets or whitespace in it have been used to break out of markup.
    /// </summary>
    public static bool IsValidEmail(string? email) =>
        !string.IsNullOrWhiteSpace(email) &&
        email.Length <= 254 &&
        EmailSyntax.IsValid(email) &&
        !email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || "\"'<>()[]\\,;:`".Contains(c));

    public async Task<bool> EmailInUseAsync(string email, int? exceptId = null)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return await _db.AdminUsers.AnyAsync(u => u.Email.ToLower() == normalized && u.Id != exceptId);
    }

    public async Task<List<AdminUser>> GetAllAdminsAsync() =>
        await _db.AdminUsers.OrderBy(u => u.Id).ToListAsync();

    public async Task<AdminUser> CreateAdminAsync(string email, string name, string password, string role = "member", string permissions = "[]")
    {
        var hash = HashPassword(password, out var salt);
        var user = new AdminUser
        {
            Email        = email,
            Name         = string.IsNullOrWhiteSpace(name) ? email : name,
            PasswordHash = hash,
            PasswordSalt = salt,
            IsOwner      = false,
            Role         = role,
            Permissions  = permissions,
            CreatedAt    = DateTime.UtcNow
        };
        _db.AdminUsers.Add(user);
        await _db.SaveChangesAsync();
        return user;
    }

    public async Task UpdatePermissionsAsync(int id, string permissionsJson)
    {
        var u = await _db.AdminUsers.FindAsync(id);
        if (u == null) return;
        u.Permissions = permissionsJson;
        await _db.SaveChangesAsync();
    }

    public async Task<bool> DeleteAdminAsync(int id)
    {
        var user = await _db.AdminUsers.FindAsync(id);
        if (user == null || user.IsOwner) return false;
        _db.AdminUsers.Remove(user);
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task UpdateEmailAsync(int id, string newEmail)
    {
        var u = await _db.AdminUsers.FindAsync(id);
        if (u == null) return;
        u.Email = newEmail;
        await _db.SaveChangesAsync();
    }

    /// <summary>Flags (or clears) the admin as having to pick a new password before using the Manager.</summary>
    public async Task SetMustChangePasswordAsync(int id, bool mustChange)
    {
        var u = await _db.AdminUsers.FindAsync(id);
        if (u == null || u.MustChangePassword == mustChange) return;
        u.MustChangePassword = mustChange;
        await _db.SaveChangesAsync();
    }

    /// <summary>
    /// Changes the password, clears any forced-change flag and rotates the SecurityStamp,
    /// revoking every existing session.
    /// </summary>
    public async Task<AdminUser?> UpdatePasswordAsync(int id, string newPassword)
    {
        var u = await _db.AdminUsers.FindAsync(id);
        if (u == null) return null;
        u.PasswordHash = HashPassword(newPassword, out var salt);
        u.PasswordSalt = salt;
        u.MustChangePassword = false;
        u.SecurityStamp = NewSecurityStamp();
        await _db.SaveChangesAsync();
        return u;
    }

    /// <summary>Turns 2FA on/off and rotates the SecurityStamp, revoking every existing session.</summary>
    public async Task<AdminUser?> SetTwoFactorAsync(int id, bool enabled, string? secret = null)
    {
        var u = await _db.AdminUsers.FindAsync(id);
        if (u == null) return null;
        u.TwoFactorEnabled = enabled;
        if (secret != null) u.TwoFactorSecret = secret;
        u.SecurityStamp = NewSecurityStamp();
        await _db.SaveChangesAsync();
        return u;
    }
}
