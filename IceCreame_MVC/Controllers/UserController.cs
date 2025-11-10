using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;

namespace IceCreame_MVC.Controllers
{
    public class UserController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        // ✅ Constructor injection for HttpClient and Session Access
        public UserController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _client = httpClientFactory.CreateClient("IgnoreSSL"); // must match Program.cs
            _client.BaseAddress = new Uri("https://localhost:7106/api/");
            _httpContextAccessor = httpContextAccessor;
        }

        // ✅ Attach JWT token from session into request headers
        private void AddJwtToken()
        {
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken"); // fixed key
            _client.DefaultRequestHeaders.Authorization = null;

            if (!string.IsNullOrEmpty(token))
            {
                _client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }
        }

        // ✅ Get logged-in user role from session
        private string? GetUserRole()
        {
            return _httpContextAccessor.HttpContext?.Session.GetString("UserRole");
        }

        // ✅ Helper: Allow only Admin
        private bool IsAdmin()
        {
            return GetUserRole() == "Admin";
        }

        // ✅ (Optional) Allow Admin or Shopkeeper
        private bool IsAdminOrShopkeeper()
        {
            var role = GetUserRole();
            return role == "Admin" || role == "Shopkeeper";
        }

        // ✅ User list (Only Admin can see)
        public async Task<IActionResult> Index(int page = 1, string? searchTerm = null)
        {
            try
            {
                if (!IsAdmin()) // or IsAdminOrShopkeeper() if you want Shopkeeper too
                    return RedirectToAction("AccessDenied", "Home");

                int pageSize = 5;
                AddJwtToken();
                var response = await _client.GetAsync("User");

                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                    return RedirectToAction("Login", "User"); // fixed

                if (!response.IsSuccessStatusCode)
                {
                    TempData["Error"] = "Failed to fetch user data.";
                    return View(new List<UserModel>());
                }

                var allUsers = JsonConvert.DeserializeObject<List<UserModel>>(
                                   await response.Content.ReadAsStringAsync()
                               ) ?? new();

                // 🔎 Filtering
                if (!string.IsNullOrEmpty(searchTerm))
                {
                    allUsers = allUsers
                        .Where(u => u.UserName != null &&
                                    u.UserName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                // 📄 Pagination
                int totalUsers = allUsers.Count;
                int totalPages = (int)Math.Ceiling(totalUsers / (double)pageSize);
                var usersOnPage = allUsers.Skip((page - 1) * pageSize).Take(pageSize).ToList();

                ViewBag.TotalPages = totalPages;
                ViewBag.CurrentPage = page;
                ViewBag.SearchTerm = searchTerm;

                return View(usersOnPage);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred: {ex.Message}";
                return View(new List<UserModel>());
            }
        }

        // ✅ Add / Edit User (Only Admin)
        public async Task<IActionResult> AddEdit(int? id)
        {
            try
            {
                if (!IsAdmin()) // or IsAdminOrShopkeeper()
                    return RedirectToAction("AccessDenied", "Home");

                if (id == null || id == 0)
                    return View(new UserModel()); // Create

                AddJwtToken();
                var response = await _client.GetAsync($"User/{id}");

                if (!response.IsSuccessStatusCode)
                    return NotFound();

                var user = JsonConvert.DeserializeObject<UserModel>(
                               await response.Content.ReadAsStringAsync()
                           );

                return View(user);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred: {ex.Message}";
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken] // ✅ protect POST
        public async Task<IActionResult> AddEdit(UserModel model)
        {
            if (!IsAdmin()) // or IsAdminOrShopkeeper()
                return RedirectToAction("AccessDenied", "Home");

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                AddJwtToken();
                var jsonData = JsonConvert.SerializeObject(model);
                var content = new StringContent(jsonData, Encoding.UTF8, "application/json");

                HttpResponseMessage response =
                    model.UserId == 0
                        ? await _client.PostAsync("User", content)        // Create
                        : await _client.PutAsync($"User/{model.UserId}", content); // Update

                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    ModelState.AddModelError("", $"API Error: {response.StatusCode} - {error}");
                    return View(model);
                }

                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"An unexpected error occurred: {ex.Message}");
                return View(model);
            }
        }

        // ✅ Delete User (Only Admin)
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                if (!IsAdmin()) // or IsAdminOrShopkeeper()
                    return RedirectToAction("AccessDenied", "Home");

                AddJwtToken();
                var response = await _client.DeleteAsync($"User/{id}");

                if (!response.IsSuccessStatusCode)
                    TempData["Error"] = "Failed to delete user.";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred while deleting: {ex.Message}";
            }

            return RedirectToAction("Index");
        }
    }
}
