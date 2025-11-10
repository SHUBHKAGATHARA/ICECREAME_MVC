using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;

namespace IceCreame_MVC.Controllers
{
    public class CategoryController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CategoryController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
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

        public async Task<IActionResult> Index()
        {
            try
            {
                var response = await _client.GetAsync("Category");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var list = JsonConvert.DeserializeObject<List<CategoryModel>>(json);
                    return View(list);
                }

                TempData["Error"] = "Failed to load categories.";
                return View(new List<CategoryModel>());
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while fetching categories: " + ex.Message;
                return View(new List<CategoryModel>());
            }
        }

        public async Task<IActionResult> AddEdit(int id = 0)
        {
            var role = HttpContext.Session.GetString("UserRole");
            
            // Only Admin/Shopkeeper can add new categories
            if (id == 0)
            {
                if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
                {
                    return RedirectToAction("Index", "Category");
                }
                return View(new CategoryModel());
            }

            try
            {
                var response = await _client.GetAsync($"Category/{id}");
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    var category = JsonConvert.DeserializeObject<CategoryModel>(json);
                    return View(category);
                }

                TempData["Error"] = "Category not found.";
                return RedirectToAction("Index");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while loading category: " + ex.Message;
                return RedirectToAction("Index");
            }
        }

        [HttpPost]
        public async Task<IActionResult> AddEdit(CategoryModel model)
        {
            var role = HttpContext.Session.GetString("UserRole");
            
            // Only Admin/Shopkeeper can save categories
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                return RedirectToAction("Index", "Category");
            }

            if (!ModelState.IsValid)
                return View(model);

            try
            {
                var jsonData = JsonConvert.SerializeObject(model);
                var content = new StringContent(jsonData, Encoding.UTF8, "application/json");

                HttpResponseMessage response;
                if (model.CategoryId == 0)
                {
                    response = await _client.PostAsync("Category", content);
                }
                else
                {
                    response = await _client.PutAsync($"Category/{model.CategoryId}", content);
                }

                if (response.IsSuccessStatusCode)
                    return RedirectToAction("Index");

                ModelState.AddModelError("", "API operation failed.");
                return View(model);
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "An error occurred: " + ex.Message);
                return View(model);
            }
        }

        public async Task<IActionResult> Delete(int id)
        {
            var role = HttpContext.Session.GetString("UserRole");
            
            // Only Admin/Shopkeeper can delete categories
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                return Json(new { success = false, message = "Unauthorized access" });
            }

            try
            {
                var response = await _client.DeleteAsync($"Category/{id}");
                if (response.IsSuccessStatusCode)
                {
                    return Json(new { success = true, message = "Category deleted successfully!" });
                }
                else
                {
                    // Read the error message from the API response if available
                    var errorContent = await response.Content.ReadAsStringAsync();
                    
                    // Try to extract the error message from the response content
                    string errorMessage = "Failed to delete category.";
                    if (!string.IsNullOrEmpty(errorContent))
                    {
                        // Remove quotes if present (API might return a quoted string)
                        errorContent = errorContent.Trim('"');
                        errorMessage = errorContent;
                    }
                    
                    return Json(new { success = false, message = errorMessage });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "An error occurred while deleting: " + ex.Message });
            }
        }
    }
}
