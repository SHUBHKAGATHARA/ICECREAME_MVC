using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;

namespace IceCreame_MVC.Controllers
{
    public class BrandController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public BrandController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _client = httpClientFactory.CreateClient();
            _client.BaseAddress = new Uri("https://localhost:7106/api/");
            _httpContextAccessor = httpContextAccessor;

            // ✅ Attach JWT token if available
            var token = _httpContextAccessor.HttpContext!.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                _client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }
        }

        // ✅ Anyone can view brands
        public async Task<IActionResult> Index(string name, int page = 1, int pageSize = 6, bool ajax = false)
        {
            try
            {
                List<BrandModel> brands = new();
                
                // Build the query string with pagination and optional search parameters
                string requestUri = $"Brand?pageNumber={page}&pageSize={pageSize}";
                if (!string.IsNullOrEmpty(name))
                {
                    requestUri += $"&name={Uri.EscapeDataString(name)}";
                }
                
                var response = await _client.GetAsync(requestUri);

                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadAsStringAsync();
                    brands = JsonConvert.DeserializeObject<List<BrandModel>>(data)!;
                    
                    // Get pagination metadata from response headers
                    if (response.Headers.TryGetValues("X-Total-Count", out var totalCountValues) && 
                        int.TryParse(totalCountValues.FirstOrDefault(), out int totalCount))
                    {
                        ViewBag.TotalCount = totalCount;
                    }
                    
                    if (response.Headers.TryGetValues("X-Total-Pages", out var totalPagesValues) && 
                        int.TryParse(totalPagesValues.FirstOrDefault(), out int totalPages))
                    {
                        ViewBag.TotalPages = totalPages;
                    }
                    
                    ViewBag.CurrentPage = page;
                    ViewBag.PageSize = pageSize;
                    ViewBag.SearchQuery = name;
                    
                    // If it's an AJAX request, return the main Index view (not partial view)
                    if (ajax)
                    {
                        return PartialView("_BrandContent", brands);
                    }
                }

                return View(brands);
            }
            catch
            {
                ViewBag.Error = "Error loading brand list.";
                return View(new List<BrandModel>());
            }
        }

        // ✅ Only Admin/Shopkeeper can open Add/Edit form
        public async Task<IActionResult> AddEdit(int? id)
        {
            var role = HttpContext.Session.GetString("UserRole");
            var userName = HttpContext.Session.GetString("UserName");

            // Debug logging
            System.Diagnostics.Debug.WriteLine($"Brand AddEdit - Role: {role}, UserName: {userName}");

            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                // Redirect to login if not authenticated, or show unauthorized if authenticated but wrong role
                if (string.IsNullOrEmpty(role))
                {
                    return RedirectToAction("Login", "Login");
                }
                else
                {
                    TempData["Error"] = "You don't have permission to access this page.";
                    return RedirectToAction("Index", "Home");
                }
            }

            try
            {
                if (id == null || id == 0)
                {
                    return View(new BrandModel()); // Create
                }

                var response = await _client.GetAsync($"Brand/{id}");

                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadAsStringAsync();
                    var brand = JsonConvert.DeserializeObject<BrandModel>(data)!;
                    return View(brand); // Edit
                }

                return NotFound();
            }
            catch
            {
                ViewBag.Error = "Error loading brand details.";
                return RedirectToAction("Index");
            }
        }

        // ✅ Only Admin/Shopkeeper can save Add/Edit
        [HttpPost]
        public async Task<IActionResult> AddEdit(BrandModel model)
        {
            var role = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                // Redirect to login if not authenticated, or show unauthorized if authenticated but wrong role
                if (string.IsNullOrEmpty(role))
                {
                    return RedirectToAction("Login", "Login");
                }
                else
                {
                    TempData["Error"] = "You don't have permission to perform this action.";
                    return RedirectToAction("Index", "Home");
                }
            }

            try
            {
                if (ModelState.IsValid)
                {
                    var content = new StringContent(JsonConvert.SerializeObject(model), Encoding.UTF8, "application/json");

                    HttpResponseMessage response;

                    if (model.BrandId == 0)
                    {
                        response = await _client.PostAsync("Brand", content); // Create
                    }
                    else
                    {
                        response = await _client.PutAsync($"Brand/{model.BrandId}", content); // Edit
                    }

                    if (response.IsSuccessStatusCode)
                        return RedirectToAction("Index");

                    ViewBag.Error = "Failed to save brand.";
                }
            }
            catch
            {
                ViewBag.Error = "An unexpected error occurred.";
            }

            return View(model);
        }

        // ✅ Only Admin/Shopkeeper can delete
        public async Task<IActionResult> Delete(int id)
        {
            var role = HttpContext.Session.GetString("UserRole");

            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                return RedirectToAction("Index", "Brand");
            }

            try
            {
                var response = await _client.DeleteAsync($"Brand/{id}");

                if (response.IsSuccessStatusCode)
                    return RedirectToAction("Index");

                ViewBag.Error = "Failed to delete brand.";
                return RedirectToAction("Index");
            }
            catch
            {
                ViewBag.Error = "Error deleting brand.";
                return RedirectToAction("Index");
            }
        }
    }
}
