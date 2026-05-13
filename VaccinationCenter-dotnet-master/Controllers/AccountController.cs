using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using VaccinationCenter.Services;
using VaccinationCenter.ViewModels;

namespace VaccinationCenter.Controllers
{
    public class AccountController : Controller
    {
        private readonly ICompteService _compteService;
        private readonly LoginAttemptService _loginAttempt;
        private readonly JwtTokenService _jwtService;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            ICompteService compteService,
            LoginAttemptService loginAttempt,
            JwtTokenService jwtService,
            ILogger<AccountController> logger)
        {
            _compteService = compteService;
            _loginAttempt = loginAttempt;
            _jwtService = jwtService;
            _logger = logger;
        }

        // ==================== MVC (Cookie) ====================

        [HttpGet]
        public IActionResult Login() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var ip = GetClientIp();

            if (_loginAttempt.IsBlocked(ip))
            {
                var remaining = _loginAttempt.GetBlockTimeRemainingMinutes(ip);
                ModelState.AddModelError("", $"Trop de tentatives. Réessayez dans {remaining} minute(s).");
                return View(model);
            }

            var compte = await _compteService.AuthenticateAsync(model.Login, model.Password);
            if (compte == null)
            {
                _loginAttempt.LoginFailed(ip);
                ModelState.AddModelError("", "Login ou mot de passe incorrect");
                return View(model);
            }

            _loginAttempt.LoginSucceeded(ip);

            var claims = new List<Claim>
            {
                new(ClaimTypes.Name, compte.Login),
                new(ClaimTypes.Role, compte.Role.ToString()),
                new("CompteId", compte.Id.ToString())
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity));

            _logger.LogInformation("Login MVC réussi pour {Login} depuis {Ip}", compte.Login, ip);

            return compte.Role == Models.Role.Admin
                ? RedirectToAction("Dashboard", "Admin")
                : RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            if (await _compteService.LoginExistsAsync(model.Login))
            {
                ModelState.AddModelError("Login", "Ce login est déjà utilisé");
                return View(model);
            }

            string? photoPath = null;
            if (model.Photo != null && model.Photo.Length > 0)
            {
                var uploadsDir = Path.Combine(
                    Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
                Directory.CreateDirectory(uploadsDir);
                var fileName = $"{Guid.NewGuid()}{Path.GetExtension(model.Photo.FileName)}";
                var filePath = Path.Combine(uploadsDir, fileName);
                using var stream = new FileStream(filePath, FileMode.Create);
                await model.Photo.CopyToAsync(stream);
                photoPath = $"/uploads/profiles/{fileName}";
            }

            await _compteService.RegisterAsync(model.Login, model.Password, photoPath);
            TempData["Success"] = "Compte créé avec succès !";
            return RedirectToAction("Login");
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        public IActionResult AccessDenied() => View();

        // ==================== API (JWT) ====================

        [HttpPost("/api/login")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ApiLogin([FromBody] LoginApiModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Login) || string.IsNullOrWhiteSpace(model.Password))
                return BadRequest(new { message = "Login et mot de passe obligatoires" });

            var ip = GetClientIp();

            if (_loginAttempt.IsBlocked(ip))
            {
                var remaining = _loginAttempt.GetBlockTimeRemainingMinutes(ip);
                return StatusCode(429, new { message = $"IP bloquée. Réessayez dans {remaining} minute(s)." });
            }

            var compte = await _compteService.AuthenticateAsync(model.Login, model.Password);
            if (compte == null)
            {
                _loginAttempt.LoginFailed(ip);
                _logger.LogWarning("Échec API login pour {Login} depuis {Ip}", model.Login, ip);
                return Unauthorized(new { message = "Login ou mot de passe incorrect" });
            }

            _loginAttempt.LoginSucceeded(ip);

            var token = _jwtService.GenerateToken(compte.Login, compte.Role.ToString());
            var refreshToken = _jwtService.GenerateRefreshToken(compte.Login, compte.Role.ToString());

            _logger.LogInformation("Login API réussi pour {Login} depuis {Ip}", compte.Login, ip);

            return Ok(new
            {
                message = "Connexion réussie",
                login = compte.Login,
                role = compte.Role.ToString(),
                token,
                refreshToken
            });
        }

        [HttpPost("/api/register")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> ApiRegister([FromBody] LoginApiModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Login) || string.IsNullOrWhiteSpace(model.Password))
                return BadRequest(new { message = "Login et mot de passe obligatoires" });

            if (await _compteService.LoginExistsAsync(model.Login))
                return BadRequest(new { message = "Login déjà utilisé" });

            await _compteService.RegisterAsync(model.Login, model.Password);
            return Ok(new { message = "Compte créé avec succès" });
        }

        [HttpPost("/api/refresh")]
        [IgnoreAntiforgeryToken]
        public IActionResult ApiRefresh([FromBody] RefreshTokenModel model)
        {
            if (string.IsNullOrWhiteSpace(model.RefreshToken))
                return BadRequest(new { message = "Refresh token manquant" });

            var principal = _jwtService.ValidateToken(model.RefreshToken, allowExpired: true);
            if (principal == null)
                return Unauthorized(new { message = "Refresh token invalide ou révoqué" });

            var username = principal.Identity?.Name;
            var role = principal.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

            if (username == null || role == null)
                return Unauthorized(new { message = "Token invalide" });

            _jwtService.RevokeToken(model.RefreshToken);

            var newToken = _jwtService.GenerateToken(username, role);
            var newRefresh = _jwtService.GenerateRefreshToken(username, role);

            return Ok(new { token = newToken, refreshToken = newRefresh });
        }

        [HttpPost("/api/logout")]
        [IgnoreAntiforgeryToken]
        public IActionResult ApiLogout([FromBody] RevokeTokenModel model)
        {
            if (!string.IsNullOrWhiteSpace(model.Token))
                _jwtService.RevokeToken(model.Token);

            return Ok(new { message = "Déconnecté" });
        }

        // ==================== Helpers ====================

        private string GetClientIp()
        {
            // Supporte les reverse proxies (nginx, etc.)
            var forwarded = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrEmpty(forwarded))
                return forwarded.Split(',')[0].Trim();

            return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        }

        // ==================== Models ====================

        public class LoginApiModel
        {
            public string Login { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
        }

        public class RefreshTokenModel
        {
            public string RefreshToken { get; set; } = string.Empty;
        }

        public class RevokeTokenModel
        {
            public string Token { get; set; } = string.Empty;
        }
    }
}