using IceCreame_MVC.Services;
using IceCreame_MVC.Models; // <-- 1. Import your models
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.IdentityModel.Tokens.Jwt; // For the role fallback

namespace IceCreame_MVC.Controllers
{
    public class LoginController : Controller
    {
        private readonly AuthService _authService;

        public LoginController(AuthService authService)
        {
            _authService = authService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Login(string Username, string Password)
        {
            var jsonData = await _authService.AuthenticateUserAsync(Username, Password);

            if (string.IsNullOrEmpty(jsonData))
            {
                ViewBag.Error = "Invalid credentials.";
                return View();
            }

            System.Diagnostics.Debug.WriteLine($"Raw API Response: {jsonData}");

            try
            {
                // --- THIS IS THE PRIMARY FIX ---
                // 2. Deserialize directly into your strongly-typed model
                var loginResponse = JsonConvert.DeserializeObject<LoginResponseModel>(jsonData);

                if (loginResponse == null || string.IsNullOrEmpty(loginResponse.Token) || loginResponse.User == null)
                {
                    ViewBag.Error = "Invalid response from server.";
                    return View();
                }

                string role = loginResponse.User.Role;

                // Fallback: If role is empty in the user object, try to get from JWT
                if (string.IsNullOrEmpty(role))
                {
                    role = GetRoleFromToken(loginResponse.Token) ?? "User"; // Default to "User"
                }

                // 3. Store the clean, strongly-typed data directly in the session
                HttpContext.Session.SetString("JWToken", loginResponse.Token);
                HttpContext.Session.SetString("UserRole", role);
                HttpContext.Session.SetString("UserName", loginResponse.User.UserName);
                HttpContext.Session.SetInt32("UserId", loginResponse.User.UserId); // <-- THE KEY FIX

                System.Diagnostics.Debug.WriteLine($"Success: Stored UserId {loginResponse.User.UserId} in session.");

                return RedirectToAction("Index", "Home");
            }
            catch (JsonException jsonEx)
            {
                // This will catch errors if the JSON doesn't match your models
                System.Diagnostics.Debug.WriteLine($"JSON Deserialization Error: {jsonEx.Message}");
                ViewBag.Error = "Error reading server response.";
                return View();
            }
        }

        // Helper method to keep the login action clean
        private string GetRoleFromToken(string token)
        {
            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jsonToken = handler.ReadJwtToken(token);
                var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == "Role" || c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role");

                if (roleClaim != null)
                {
                    System.Diagnostics.Debug.WriteLine($"Extracted role from JWT: '{roleClaim.Value}'");
                    return roleClaim.Value ?? "User";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error parsing JWT: {ex.Message}");
            }
            return null; // Return null if not found
        }

        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            return View();
        }
    }
}