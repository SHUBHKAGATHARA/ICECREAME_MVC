using System.Diagnostics;
using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;

namespace IceCreame_MVC.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;

        public HomeController(ILogger<HomeController> logger)
        {
            _logger = logger;
        }

        public IActionResult Index()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        public IActionResult AccessDenied()
        {
            return View();
        }
        
        [HttpGet]
        [Route("api/Dashboard/stats")]
        public async Task<IActionResult> GetDashboardStats()
        {
            try
            {
                // Use HttpClient to fetch data from API
                using (var client = new HttpClient())
                {
                    client.BaseAddress = new Uri("https://localhost:7106/api/");
                    
                    // Get dashboard stats directly from the new Dashboard API endpoint
                    var response = await client.GetAsync("Dashboard/stats");
                    
                    if (response.IsSuccessStatusCode)
                    {
                        var statsJson = await response.Content.ReadAsStringAsync();
                        var stats = JsonConvert.DeserializeObject<dynamic>(statsJson);
                        return Json(stats);
                    }
                    else
                    {
                        _logger.LogWarning($"API returned non-success status code: {response.StatusCode}");
                        
                        // Fallback to default values if API call fails
                        return Json(new
                        {
                            TotalUsers = 0,
                            TotalProducts = 0,
                            TotalOrders = 0,
                            TotalRevenue = 0M
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching dashboard stats");
                return StatusCode(500, new { error = "Failed to fetch dashboard stats" });
            }
        }

        public async Task<IActionResult> Dashboard()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
                return RedirectToAction("Login", "Login");
            
            // Create a new instance of DashboardViewModel
            var model = new DashboardViewModel
            {
                TotalUsers = 0,
                TotalProducts = 0,
                TotalOrders = 0,
                TotalRevenue = 0
            };
            
            // Check if the user wants to use the enhanced dashboard
            var useEnhancedDashboard = true; // You can make this configurable via user preferences
            if (useEnhancedDashboard)
            {
                return await EnhancedDashboard();
            }
            
            // Use HttpClient to fetch data from API
            using (var client = new HttpClient())
            {
                client.BaseAddress = new Uri("https://localhost:7106/api/");
                
                try
                {
                    // Get total users
                    var userResponse = await client.GetAsync("User");
                    if (userResponse.IsSuccessStatusCode)
                    {
                        var userJson = await userResponse.Content.ReadAsStringAsync();
                        var users = JsonConvert.DeserializeObject<List<object>>(userJson);
                        model.TotalUsers = users?.Count ?? 0;
                        
                        // Fetch real user activity data from API
                        var userActivityResponse = await client.GetAsync("User/activity");
                        if (userActivityResponse.IsSuccessStatusCode)
                        {
                            var userActivityJson = await userActivityResponse.Content.ReadAsStringAsync();
                            var userActivity = JsonConvert.DeserializeObject<List<UserActivityData>>(userActivityJson);
                            if (userActivity != null && userActivity.Any())
                            {
                                model.UserActivity = userActivity;
                            }
                            else
                            {
                                // Fallback to sample data if API returns empty
                                var today = DateTime.Today;
                                for (int i = 6; i >= 0; i--)
                                {
                                    var day = today.AddDays(-i);
                                    model.UserActivity.Add(new UserActivityData
                                    {
                                        Day = day.ToString("MMM dd"),
                                        NewUsers = new Random().Next(1, 10),
                                        ActiveUsers = new Random().Next(10, 30)
                                    });
                                }
                            }
                        }
                    }
                    
                    // Get total products
                    var productResponse = await client.GetAsync("Product");
                    if (productResponse.IsSuccessStatusCode)
                    {
                        var productJson = await productResponse.Content.ReadAsStringAsync();
                        var products = JsonConvert.DeserializeObject<List<object>>(productJson);
                        model.TotalProducts = products?.Count ?? 0;
                    }
                    
                    // Get orders and calculate total revenue
                    var orderResponse = await client.GetAsync("Order");
                    if (orderResponse.IsSuccessStatusCode)
                    {
                        var orderJson = await orderResponse.Content.ReadAsStringAsync();
                        var orders = JsonConvert.DeserializeObject<List<OrderModel>>(orderJson);
                        model.TotalOrders = orders?.Count ?? 0;
                        
                        // Calculate total revenue from orders
                        if (orders != null && orders.Any())
                        {
                            model.TotalRevenue = orders.Sum(o => o.TotalAmount ?? 0);
                        }
                        
                        // Get real-time user revenue order count
                        var userRevenueResponse = await client.GetAsync("Order/user-revenue-count");
                        if (userRevenueResponse.IsSuccessStatusCode)
                        {
                            var userRevenueJson = await userRevenueResponse.Content.ReadAsStringAsync();
                            var userRevenueData = JsonConvert.DeserializeObject<List<UserRevenueData>>(userRevenueJson);
                            if (userRevenueData != null && userRevenueData.Any())
                            {
                                model.UserRevenueOrderCount = userRevenueData;
                            }
                        }
                    }
                    
                    // Get categories and generate sample product distribution
                    var categoryResponse = await client.GetAsync("Category");
                    if (categoryResponse.IsSuccessStatusCode)
                    {
                        var categoryJson = await categoryResponse.Content.ReadAsStringAsync();
                        var categories = JsonConvert.DeserializeObject<List<dynamic>>(categoryJson);
                        
                        // Try to get real product distribution by category
                        var productDistributionResponse = await client.GetAsync("Category/products/count");
                        if (productDistributionResponse.IsSuccessStatusCode)
                        {
                            var distributionJson = await productDistributionResponse.Content.ReadAsStringAsync();
                            var distribution = JsonConvert.DeserializeObject<List<CategoryData>>(distributionJson);
                            if (distribution != null && distribution.Any())
                            {
                                model.ProductsByCategory = distribution;
                            }
                            else if (categories != null)
                            {
                                // If distribution API fails but we have categories, query each category
                                foreach (var category in categories)
                                {
                                    var categoryId = category.categoryId?.ToString();
                                    var categoryName = category.categoryName?.ToString() ?? "Unknown";
                                    
                                    if (!string.IsNullOrEmpty(categoryId))
                                    {
                                        var countResponse = await client.GetAsync($"Product/count?categoryId={categoryId}");
                                        if (countResponse.IsSuccessStatusCode)
                                        {
                                            var countJson = await countResponse.Content.ReadAsStringAsync();
                                            var count = JsonConvert.DeserializeObject<int>(countJson);
                                            
                                            model.ProductsByCategory.Add(new CategoryData
                                            {
                                                CategoryName = categoryName,
                                                ProductCount = count
                                            });
                                        }
                                        else
                                        {
                                            // Fallback to random count if API call fails
                                            model.ProductsByCategory.Add(new CategoryData
                                            {
                                                CategoryName = categoryName,
                                                ProductCount = new Random().Next(5, 25)
                                            });
                                        }
                                    }
                                }
                            }
                            else
                            {
                                // Sample data if no categories found
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Ice Cream", ProductCount = 15 });
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Gelato", ProductCount = 10 });
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Frozen Yogurt", ProductCount = 8 });
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Sorbet", ProductCount = 5 });
                            }
                        }
                    }
                    
                    // Change the variable name to avoid redeclaration
                    var orderResponse2 = await client.GetAsync("Order");
                    if (orderResponse2.IsSuccessStatusCode)
                    {
                        var orderJson = await orderResponse2.Content.ReadAsStringAsync();
                        var orders = JsonConvert.DeserializeObject<List<object>>(orderJson);
                        model.TotalOrders = orders?.Count ?? 0;

                        // Fetch real monthly sales data from API
                        var monthlySalesResponse = await client.GetAsync("Order/monthly-sales");
                        if (monthlySalesResponse.IsSuccessStatusCode)
                        {
                            var monthlySalesJson = await monthlySalesResponse.Content.ReadAsStringAsync();
                            var monthlySales = JsonConvert.DeserializeObject<List<MonthlyData>>(monthlySalesJson);
                            
                            if (monthlySales != null && monthlySales.Any())
                            {
                                model.MonthlySales = monthlySales;
                            }
                            else
                            {
                                // Fallback to sample data if API returns empty
                                var currentMonth = DateTime.Today.Month;
                                var currentYear = DateTime.Today.Year;
                                
                                for (int i = 5; i >= 0; i--)
                                {
                                    var month = currentMonth - i;
                                    var year = currentYear;
                                    
                                    if (month <= 0)
                                    {
                                        month += 12;
                                        year -= 1;
                                    }
                                    
                                    var monthName = new DateTime(year, month, 1).ToString("MMM");
                                    model.MonthlySales.Add(new MonthlyData
                                    {
                                        Month = monthName,
                                        Sales = new Random().Next(5000, 20000),
                                        OrderCount = new Random().Next(50, 200)
                                    });
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error fetching dashboard data");
                }
                
                return View(model);
            }
        }

        // Profile Settings Page
        public IActionResult ProfileSettings()
        {
            var userName = HttpContext.Session.GetString("UserName");
            if (string.IsNullOrEmpty(userName))
                return RedirectToAction("Login", "Login");

            ViewBag.UserName = userName;
            ViewBag.Role = HttpContext.Session.GetString("UserRole");
            ViewBag.UserId = HttpContext.Session.GetString("UserId");

            return View(); // Create a corresponding view
        }

        // Logout method
        public IActionResult Logout()
        {
            HttpContext.Session.Clear(); // Clear all session values
            return RedirectToAction("Login", "Login"); // Redirect to login page
        }

        // Debug session information
        public IActionResult DebugSession()
        {
            var sessionInfo = new
            {
                UserRole = HttpContext.Session.GetString("UserRole"),
                UserName = HttpContext.Session.GetString("UserName"),
                UserId = HttpContext.Session.GetString("UserId"),
                JWToken = HttpContext.Session.GetString("JWToken") != null ? "Present" : "Not Present",
                SessionId = HttpContext.Session.Id,
                IsSessionActive = HttpContext.Session.Keys.Any(),
                AllSessionKeys = HttpContext.Session.Keys.ToList()
            };

            return Json(sessionInfo);
        }

        // Test session page
        public IActionResult TestSession()
        {
            ViewBag.UserRole = HttpContext.Session.GetString("UserRole");
            ViewBag.UserName = HttpContext.Session.GetString("UserName");
            ViewBag.UserId = HttpContext.Session.GetString("UserId");
            ViewBag.SessionId = HttpContext.Session.Id;
            ViewBag.SessionKeys = HttpContext.Session.Keys.ToList();
            return View();
        }

        // Enhanced Dashboard with interactive charts and visualizations
        public async Task<IActionResult> EnhancedDashboard()
        {
            var role = HttpContext.Session.GetString("UserRole");
            if (string.IsNullOrEmpty(role) || (role != "Admin" && role != "Shopkeeper"))
                return RedirectToAction("Login", "Login");
            
            // Create a new instance of DashboardViewModel
            var model = new DashboardViewModel
            {
                TotalUsers = 0,
                TotalProducts = 0,
                TotalOrders = 0,
                TotalRevenue = 0
            };
            
            // Use HttpClient to fetch data from API
            using (var client = new HttpClient())
            {
                client.BaseAddress = new Uri("https://localhost:7106/api/");
                
                try
                {
                    // Get total users
                    var userResponse = await client.GetAsync("User");
                    if (userResponse.IsSuccessStatusCode)
                    {
                        var userJson = await userResponse.Content.ReadAsStringAsync();
                        var users = JsonConvert.DeserializeObject<List<object>>(userJson);
                        model.TotalUsers = users?.Count ?? 0;
                        
                        // Fetch real user activity data from API
                        var userActivityResponse = await client.GetAsync("User/activity");
                        if (userActivityResponse.IsSuccessStatusCode)
                        {
                            var userActivityJson = await userActivityResponse.Content.ReadAsStringAsync();
                            var userActivity = JsonConvert.DeserializeObject<List<UserActivityData>>(userActivityJson);
                            if (userActivity != null && userActivity.Any())
                            {
                                model.UserActivity = userActivity;
                            }
                            else
                            {
                                // Fallback to sample data if API returns empty
                                var today = DateTime.Today;
                                for (int i = 6; i >= 0; i--)
                                {
                                    var day = today.AddDays(-i);
                                    model.UserActivity.Add(new UserActivityData
                                    {
                                        Day = day.ToString("MMM dd"),
                                        NewUsers = new Random().Next(1, 10),
                                        ActiveUsers = new Random().Next(10, 30)
                                    });
                                }
                            }
                        }
                    }
                    
                    // Get total products
                    var productResponse = await client.GetAsync("Product");
                    if (productResponse.IsSuccessStatusCode)
                    {
                        var productJson = await productResponse.Content.ReadAsStringAsync();
                        var products = JsonConvert.DeserializeObject<List<object>>(productJson);
                        model.TotalProducts = products?.Count ?? 0;
                    }
                    
                    // Get orders and calculate total revenue
                    var orderResponse = await client.GetAsync("Order");
                    if (orderResponse.IsSuccessStatusCode)
                    {
                        var orderJson = await orderResponse.Content.ReadAsStringAsync();
                        var orders = JsonConvert.DeserializeObject<List<OrderModel>>(orderJson);
                        model.TotalOrders = orders?.Count ?? 0;
                        
                        // Calculate total revenue from orders
                        if (orders != null && orders.Any())
                        {
                            model.TotalRevenue = orders.Sum(o => o.TotalAmount);
                        }
                        
                        // Get real-time user revenue order count
                        var userRevenueResponse = await client.GetAsync("Order/user-revenue-count");
                        if (userRevenueResponse.IsSuccessStatusCode)
                        {
                            var userRevenueJson = await userRevenueResponse.Content.ReadAsStringAsync();
                            var userRevenueData = JsonConvert.DeserializeObject<List<UserRevenueData>>(userRevenueJson);
                            if (userRevenueData != null && userRevenueData.Any())
                            {
                                model.UserRevenueOrderCount = userRevenueData;
                            }
                        }
                    }
                    
                    // Get categories and generate sample product distribution
                    var categoryResponse = await client.GetAsync("Category");
                    if (categoryResponse.IsSuccessStatusCode)
                    {
                        var categoryJson = await categoryResponse.Content.ReadAsStringAsync();
                        var categories = JsonConvert.DeserializeObject<List<dynamic>>(categoryJson);
                        
                        // Try to get real product distribution by category
                        var productDistributionResponse = await client.GetAsync("Category/products/count");
                        if (productDistributionResponse.IsSuccessStatusCode)
                        {
                            var distributionJson = await productDistributionResponse.Content.ReadAsStringAsync();
                            var distribution = JsonConvert.DeserializeObject<List<CategoryData>>(distributionJson);
                            if (distribution != null && distribution.Any())
                            {
                                model.ProductsByCategory = distribution;
                            }
                            else if (categories != null)
                            {
                                // If distribution API fails but we have categories, query each category
                                foreach (var category in categories)
                                {
                                    var categoryId = category.categoryId?.ToString();
                                    var categoryName = category.categoryName?.ToString() ?? "Unknown";
                                    
                                    if (!string.IsNullOrEmpty(categoryId))
                                    {
                                        var countResponse = await client.GetAsync($"Product/count?categoryId={categoryId}");
                                        if (countResponse.IsSuccessStatusCode)
                                        {
                                            var countJson = await countResponse.Content.ReadAsStringAsync();
                                            var count = JsonConvert.DeserializeObject<int>(countJson);
                                            
                                            model.ProductsByCategory.Add(new CategoryData
                                            {
                                                CategoryName = categoryName,
                                                ProductCount = count
                                            });
                                        }
                                        else
                                        {
                                            // Fallback to random count if API call fails
                                            model.ProductsByCategory.Add(new CategoryData
                                            {
                                                CategoryName = categoryName,
                                                ProductCount = new Random().Next(5, 25)
                                            });
                                        }
                                    }
                                }
                            }
                            else
                            {
                                // Sample data if no categories found
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Ice Cream", ProductCount = 15 });
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Gelato", ProductCount = 10 });
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Frozen Yogurt", ProductCount = 8 });
                                model.ProductsByCategory.Add(new CategoryData { CategoryName = "Sorbet", ProductCount = 5 });
                            }
                        }
                    }
                    
                    // Fetch monthly sales data
                    var monthlySalesResponse = await client.GetAsync("Order/monthly-sales");
                    if (monthlySalesResponse.IsSuccessStatusCode)
                    {
                        var monthlySalesJson = await monthlySalesResponse.Content.ReadAsStringAsync();
                        var monthlySales = JsonConvert.DeserializeObject<List<MonthlyData>>(monthlySalesJson);
                        
                        if (monthlySales != null && monthlySales.Any())
                        {
                            model.MonthlySales = monthlySales;
                        }
                        else
                        {
                            // Fallback to sample data if API returns empty
                            var currentMonth = DateTime.Today.Month;
                            var currentYear = DateTime.Today.Year;
                            
                            for (int i = 5; i >= 0; i--)
                            {
                                var month = currentMonth - i;
                                var year = currentYear;
                                
                                if (month <= 0)
                                {
                                    month += 12;
                                    year -= 1;
                                }
                                
                                var monthName = new DateTime(year, month, 1).ToString("MMM");
                                model.MonthlySales.Add(new MonthlyData
                                {
                                    Month = monthName,
                                    Sales = new Random().Next(5000, 20000),
                                    OrderCount = new Random().Next(50, 200)
                                });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error fetching enhanced dashboard data");
                }
                
                return View("EnhancedDashboard", model);
            }
        }
        
        // Test API response
        public async Task<IActionResult> TestApiResponse()
        {
            try
            {
                var httpClientFactory = HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>();
                var client = httpClientFactory.CreateClient("IgnoreSSL");
                
                // Test with a sample login request
                var testData = new { UserName = "admin", Password = "admin" };
                var content = new StringContent(
                    Newtonsoft.Json.JsonConvert.SerializeObject(testData),
                    System.Text.Encoding.UTF8,
                    "application/json"
                );
                
                var response = await client.PostAsync("User/login", content);
                var responseContent = await response.Content.ReadAsStringAsync();
                
                ViewBag.ApiResponse = responseContent;
                ViewBag.StatusCode = response.StatusCode;
                ViewBag.IsSuccess = response.IsSuccessStatusCode;
                
                return View();
            }
            catch (Exception ex)
            {
                ViewBag.Error = ex.Message;
                return View();
            }
        }
    }
}
