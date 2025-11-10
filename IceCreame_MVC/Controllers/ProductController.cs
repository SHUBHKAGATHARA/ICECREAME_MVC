using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Newtonsoft.Json;
using System.Text;
using System.Web; // Using for HttpUtility
using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace IceCreame_MVC.Controllers
{
    public class ProductController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ProductController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _client = httpClientFactory.CreateClient();
            _client.BaseAddress = new Uri("https://localhost:7106/api/");
            _httpContextAccessor = httpContextAccessor;
        }

        // ✅ Private helper to add JWT token, following DRY principle
        private void AddJwtToken()
        {
            var token = _httpContextAccessor.HttpContext?.Session?.GetString("JWToken");
            _client.DefaultRequestHeaders.Authorization = null;
            if (!string.IsNullOrEmpty(token))
            {
                _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }
        }
        
        // Helper method to get current user ID from session or JWT token
        private int GetCurrentUserId()
        {
            // Try to get UserId from session
            int? userId = _httpContextAccessor.HttpContext?.Session.GetInt32("UserId");
            if (userId.HasValue && userId.Value > 0)
            {
                return userId.Value;
            }

            // If not in session, try to get from JWT token
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                
                // Try multiple possible claim types for user ID
                var userIdClaim = jwt.Claims.FirstOrDefault(c => 
                    c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase) || 
                    c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase) || 
                    c.Type == "sub" || 
                    c.Type == "id" || 
                    c.Type == "nameid" ||
                    c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier");
                    
                if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId))
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetInt32("UserId", parsedUserId);
                    return parsedUserId;
                }
            }

            // If we couldn't get a valid user ID, return 0
            return 0;
        }

        // ✅ Updated: Index action now supports both traditional and AJAX requests
        public async Task<IActionResult> Index(string? searchTerm, string? brand, string? category, string? priceRange, string? sortBy, int page = 1, int pageSize = 8, bool ajax = false)
        {
            AddJwtToken();
            var products = new List<ProductModel>();

            try
            {
                // --- Build a dynamic query string for the API call (this is still needed) ---
                var queryParams = HttpUtility.ParseQueryString(string.Empty);
                queryParams["page"] = page.ToString();
                queryParams["pageSize"] = pageSize.ToString();
                if (!string.IsNullOrEmpty(searchTerm)) queryParams["searchTerm"] = searchTerm;
                if (!string.IsNullOrEmpty(brand)) queryParams["brand"] = brand;
                if (!string.IsNullOrEmpty(category)) queryParams["category"] = category;
                if (!string.IsNullOrEmpty(priceRange)) queryParams["priceRange"] = priceRange;
                if (!string.IsNullOrEmpty(sortBy)) queryParams["sortBy"] = sortBy;

                var response = await _client.GetAsync($"Product?{queryParams}");

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    products = JsonConvert.DeserializeObject<List<ProductModel>>(json) ?? new List<ProductModel>();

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
                
                // If it's an AJAX request, return partial view
                if (ajax)
                {
                    return PartialView("_ProductContent", products);
                }
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                ViewBag.ErrorMessage = $"Error loading products: {errorContent}";
            }

                // Pass current filters and sort order back to the view
                ViewBag.SearchTerm = searchTerm;
                ViewBag.Brand = brand;
                ViewBag.Category = category;
                ViewBag.PriceRange = priceRange;
                ViewBag.SortBy = sortBy;

                // --- Load filter options on EVERY request now, since AJAX is removed ---
                // Load brands for filter
                var brandResponse = await _client.GetAsync("Brand");
                if (brandResponse.IsSuccessStatusCode)
                {
                    var brandJson = await brandResponse.Content.ReadAsStringAsync();
                    var brands = JsonConvert.DeserializeObject<List<BrandModel>>(brandJson);
                    ViewBag.Brands = brands?.Select(b => b.BrandName).Distinct().ToList() ?? new List<string?>();
                }

                // Load categories for filter
                var categoryResponse = await _client.GetAsync("Category");
                if (categoryResponse.IsSuccessStatusCode)
                {
                    var categoryJson = await categoryResponse.Content.ReadAsStringAsync();
                    var categories = JsonConvert.DeserializeObject<List<CategoryModel>>(categoryJson);
                    ViewBag.Categories = categories?.Select(c => c.CategoryName).Distinct().ToList() ?? new List<string?>();
                }

                // Define price ranges for filter
                ViewBag.PriceRanges = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("0-100", "₹0 - ₹100"),
                    new KeyValuePair<string, string>("100-200", "₹100 - ₹200"),
                    new KeyValuePair<string, string>("200-500", "₹200 - ₹500"),
                    new KeyValuePair<string, string>("500-1000", "₹500 - ₹1000"),
                    new KeyValuePair<string, string>("1000+", "₹1000+")
                };

                // The action now always returns the full view
                return View(products);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in Product Index: {ex.Message}");
                ViewBag.ErrorMessage = "An error occurred while loading products. Please try again later.";
                return View(new List<ProductModel>()); // Return the full view with an empty list on error
            }
        }

        [HttpGet]
        public async Task<IActionResult> AddEdit(int? id)
        {
            var role = _httpContextAccessor.HttpContext?.Session?.GetString("UserRole");
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                TempData["Error"] = "You don't have permission to access this page.";
                return string.IsNullOrEmpty(role) ? RedirectToAction("Login", "Login") : RedirectToAction("Index", "Home");
            }

            AddJwtToken();

            // Load Brand list
            var brandResponse = await _client.GetAsync("Brand");
            if (brandResponse.IsSuccessStatusCode)
            {
                var json = await brandResponse.Content.ReadAsStringAsync();
                ViewBag.BrandList = new SelectList(JsonConvert.DeserializeObject<List<BrandModel>>(json), "BrandId", "BrandName");
            }

            // Load Category list
            var categoryResponse = await _client.GetAsync("Category");
            if (categoryResponse.IsSuccessStatusCode)
            {
                var json = await categoryResponse.Content.ReadAsStringAsync();
                ViewBag.CategoryList = new SelectList(JsonConvert.DeserializeObject<List<CategoryModel>>(json), "CategoryId", "CategoryName");
            }

            if (id.HasValue)
            {
                var productResponse = await _client.GetAsync($"Product/{id}");
                if (productResponse.IsSuccessStatusCode)
                {
                    var product = JsonConvert.DeserializeObject<ProductModel>(await productResponse.Content.ReadAsStringAsync());
                    return View(product);
                }
            }

            return View(new ProductModel());
        }

        // Buy Now functionality - Direct order from product
        [HttpGet]
        public async Task<IActionResult> OrderFromProduct(int productId)
        {
            // Check if user is logged in
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (string.IsNullOrEmpty(token))
            {
                TempData["Error"] = "Please log in to place an order.";
                return RedirectToAction("Login", "Login", new { returnUrl = Url.Action("OrderFromProduct", "Product", new { productId }) });
            }

            // Add JWT token to client
            AddJwtToken();

            // Get current user ID
            var currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "Unable to identify user. Please log in again.";
                return RedirectToAction("Login", "Login");
            }

            // Get product details
            var productResponse = await _client.GetAsync($"Product/{productId}");
            if (!productResponse.IsSuccessStatusCode)
            {
                TempData["Error"] = "Product not found.";
                return RedirectToAction("Index");
            }

            var productJson = await productResponse.Content.ReadAsStringAsync();
            var product = JsonConvert.DeserializeObject<ProductModel>(productJson);

            if (product == null)
            {
                TempData["Error"] = "Product information could not be loaded.";
                return RedirectToAction("Index");
            }

            // Create order with default values
            var orderModel = new OrderModel
            {
                OrderName = $"Order for {product.ProductName}",
                UserId = currentUserId,
                OrderDate = DateTime.Now,
                TotalAmount = product.Price,
                Status = "Pending"
            };

            // Create order via API
            var formContent = new MultipartFormDataContent();
            formContent.Add(new StringContent(orderModel.OrderName), "OrderName");
            formContent.Add(new StringContent(orderModel.UserId.ToString()), "UserId");
            formContent.Add(new StringContent(orderModel.OrderDate.ToString("o")), "OrderDate");
            formContent.Add(new StringContent(orderModel.TotalAmount?.ToString(CultureInfo.InvariantCulture) ?? "0"), "TotalAmount");
            formContent.Add(new StringContent(orderModel.Status ?? "Pending"), "Status");

            var orderResponse = await _client.PostAsync("Order", formContent);
            if (!orderResponse.IsSuccessStatusCode)
            {
                TempData["Error"] = "Failed to create order.";
                return RedirectToAction("Index");
            }

            // Get the created order ID
            var orderContent = await orderResponse.Content.ReadAsStringAsync();
            var createdOrder = JsonConvert.DeserializeObject<OrderModel>(orderContent);

            if (createdOrder == null || createdOrder.OrderId <= 0)
            {
                TempData["Error"] = "Order was created but could not be retrieved.";
                return RedirectToAction("Index", "Order");
            }

            // Create order item for the product
            var orderItem = new OrderItemModel
            {
                OrderId = createdOrder.OrderId,
                ProductId = productId,
                Quantity = 1,
                UnitPrice = product.Price,
                ProductName = product.ProductName
            };

            // Add order item via API
            var orderItemContent = new StringContent(
                JsonConvert.SerializeObject(orderItem),
                Encoding.UTF8,
                "application/json");

            var orderItemResponse = await _client.PostAsync($"Order/{createdOrder.OrderId}/items", orderItemContent);
            if (!orderItemResponse.IsSuccessStatusCode)
            {
                TempData["Warning"] = "Order created but failed to add product to order.";
            }

            TempData["Success"] = "Order created successfully!";
            TempData["OrderId"] = createdOrder.OrderId;
            return RedirectToAction("Details", "Order", new { id = createdOrder.OrderId });
        }

        [HttpPost]
        public async Task<IActionResult> AddEdit(ProductModel product)
        {
            var role = _httpContextAccessor.HttpContext?.Session?.GetString("UserRole");
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                TempData["Error"] = "You don't have permission to perform this action.";
                return string.IsNullOrEmpty(role) ? RedirectToAction("Login", "Login") : RedirectToAction("Index", "Home");
            }

            // Check if ModelState is valid
            if (!ModelState.IsValid)
            {
                // Reload dropdown data for the view
                await LoadDropdownData();
                return View(product);
            }

            // Validate image is provided for new products
            if (product.ProductId == 0 && (product.ProductFile == null || product.ProductFile.Length == 0))
            {
                ModelState.AddModelError("ProductFile", "Product image is required");
                await LoadDropdownData();
                return View(product);
            }
            
            // Validate image file type
            if (product.ProductFile != null && product.ProductFile.Length > 0)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".gif" };
                var extension = Path.GetExtension(product.ProductFile.FileName).ToLowerInvariant();
                
                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError("ProductFile", "Only .jpg, .jpeg, .png and .gif files are allowed");
                    await LoadDropdownData();
                    return View(product);
                }
                
                // Check file size (max 5MB)
                if (product.ProductFile.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("ProductFile", "Image file size cannot exceed 5MB");
                    await LoadDropdownData();
                    return View(product);
                }
            }

            AddJwtToken();

            HttpResponseMessage response;

            if (product.ProductFile != null && product.ProductFile.Length > 0)
            {
                using var formContent = new MultipartFormDataContent();
                // ... (multipart form content logic remains the same)
                formContent.Add(new StringContent(product.ProductName ?? ""), "ProductName");
                formContent.Add(new StringContent(product.Description ?? ""), "Description");
                formContent.Add(new StringContent(product.Price?.ToString() ?? "0"), "Price");
                formContent.Add(new StringContent(product.BrandId?.ToString() ?? "0"), "BrandId");
                formContent.Add(new StringContent(product.CategoryId?.ToString() ?? "0"), "CategoryId");

                using var fileContent = new StreamContent(product.ProductFile.OpenReadStream());
                fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(product.ProductFile.ContentType);
                formContent.Add(fileContent, "ProductFile", product.ProductFile.FileName);

                if (product.ProductId > 0)
                {
                    formContent.Add(new StringContent(product.ProductId.ToString()), "ProductId");
                    response = await _client.PutAsync($"Product/{product.ProductId}", formContent);
                }
                else
                {
                    response = await _client.PostAsync("Product", formContent);
                }
            }
            else
            {
                var jsonData = JsonConvert.SerializeObject(product);
                var content = new StringContent(jsonData, Encoding.UTF8, "application/json");

                if (product.ProductId > 0)
                {
                    response = await _client.PutAsync($"Product/{product.ProductId}", content);
                }
                else
                {
                    response = await _client.PostAsync("Product", content);
                }
            }

            if (response.IsSuccessStatusCode)
            {
                TempData["Success"] = "Product saved successfully!";
                return RedirectToAction("Index");
            }

            TempData["Error"] = "Failed to save the product. " + await response.Content.ReadAsStringAsync();
            // Reload dropdown data
            await LoadDropdownDataForEdit(product);
            return View(product);
        }

        private async Task LoadDropdownDataForEdit(ProductModel product)
        {
            // Load brands for dropdown
            var brandResponse = await _client.GetAsync("Brand");
            if (brandResponse.IsSuccessStatusCode)
            {
                var json = await brandResponse.Content.ReadAsStringAsync();
                ViewBag.BrandList = new SelectList(JsonConvert.DeserializeObject<List<BrandModel>>(json), "BrandId", "BrandName");
            }
            
            // Load categories for dropdown
            var categoryResponse = await _client.GetAsync("Category");
            if (categoryResponse.IsSuccessStatusCode)
            {
                var json = await categoryResponse.Content.ReadAsStringAsync();
                ViewBag.CategoryList = new SelectList(JsonConvert.DeserializeObject<List<CategoryModel>>(json), "CategoryId", "CategoryName");
            }
        }

        // Helper method to load dropdown data for brands and categories
        private async Task LoadDropdownData()
        {
            // Load Brand list
            var brandResponse = await _client.GetAsync("Brand");
            if (brandResponse.IsSuccessStatusCode)
            {
                var json = await brandResponse.Content.ReadAsStringAsync();
                ViewBag.BrandList = new SelectList(JsonConvert.DeserializeObject<List<BrandModel>>(json), "BrandId", "BrandName");
            }

            // Load Category list
            var categoryResponse = await _client.GetAsync("Category");
            if (categoryResponse.IsSuccessStatusCode)
            {
                var json = await categoryResponse.Content.ReadAsStringAsync();
                ViewBag.CategoryList = new SelectList(JsonConvert.DeserializeObject<List<CategoryModel>>(json), "CategoryId", "CategoryName");
            }
        }

        public async Task<IActionResult> Delete(int id)
        {
            var role = _httpContextAccessor.HttpContext?.Session?.GetString("UserRole");
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
            {
                TempData["Error"] = "You don't have permission to perform this action.";
                return string.IsNullOrEmpty(role) ? RedirectToAction("Login", "Login") : RedirectToAction("Index", "Home");
            }

            AddJwtToken();

            var response = await _client.DeleteAsync($"Product/{id}");
            if (response.IsSuccessStatusCode)
            {
                TempData["Success"] = "Product deleted successfully.";
            }
            else
            {
                TempData["Error"] = "Failed to delete the product.";
            }
            return RedirectToAction("Index");
        }
        
        // This method was removed to avoid duplication with the more comprehensive OrderFromProduct method above
    }
}
