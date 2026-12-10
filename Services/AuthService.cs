using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using melee_tracker_capstone.Data;
using melee_tracker_capstone.Data.Entities;
using melee_tracker_capstone.DTOs;

namespace melee_tracker_capstone.Services
{
    public class AuthService
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;

        public AuthService(AppDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        public async Task<TokenResponse> Register(RegisterRequest request) 
        {
            // Check if email already exists
            var emailExists = await _context.Users.AnyAsync(u => u.Email == request.Email);

            if (emailExists) return null;

            var user = new User
            {
                Id = Guid.NewGuid(),
                Email = request.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                CreatedAt = DateTime.UtcNow,
            };

            // Add user to the db
            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return GenerateToken(user);
        }

        public async Task<TokenResponse?> Login(LoginRequest request)
        {
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == request.Email);

            if (user == null) return null;

            var passwordValid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
            if (!passwordValid) return null;

            return GenerateToken(user);
        }

        // Profile details that can change after login, so /me reads them from the database
        public async Task<(string? connectCode, string? startggPlayerId)> GetProfileDetailsAsync(Guid userId)
        {
            var details = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => new { u.ConnectCode, u.StartggPlayerId })
                .FirstOrDefaultAsync();

            return (details?.ConnectCode, details?.StartggPlayerId);
        }

        // Returns null on success, or an error message to show the user
        public async Task<string?> SetConnectCodeAsync(Guid userId, string? connectCode)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return "User not found.";

            var code = connectCode?.Trim().ToUpperInvariant();

            if (string.IsNullOrEmpty(code))
            {
                user.ConnectCode = null; // clearing the code
            }
            else
            {
                // Slippi connect codes look like ABC#123
                if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z0-9]{1,8}#[0-9]{1,4}$"))
                    return "That doesn't look like a Slippi connect code. It should look like ABC#123.";

                var takenByOther = await _context.Users.AnyAsync(u => u.Id != userId && u.ConnectCode == code);
                if (takenByOther)
                    return "That connect code is already used by another account.";

                user.ConnectCode = code;
            }

            await _context.SaveChangesAsync();
            return null;
        }

        private TokenResponse GenerateToken(User user) 
        {
            var secret = _config["Jwt:Secret"]!;
            var issuer = _config["Jwt:Issuer"]!;
            var audience = _config["Jwt:Audience"]!;
            var expiryMinutes = int.Parse(_config["Jwt:ExpiryMinutes"]!);

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
            var expiry = DateTime.UtcNow.AddMinutes(expiryMinutes);

            var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("role", user.Role)
        };

            var token = new JwtSecurityToken(
                issuer: issuer,
                audience: audience,
                claims: claims,
                expires: expiry,
                signingCredentials: credentials
            );

            return new TokenResponse
            {
                Token = new JwtSecurityTokenHandler().WriteToken(token),
                ExpiresAt = expiry
            };
        }
    }
}
