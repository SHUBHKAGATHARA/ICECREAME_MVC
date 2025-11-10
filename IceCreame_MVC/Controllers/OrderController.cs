using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Text;
using System.Globalization;

namespace IceCreame_MVC.Controllers
{
    public class OrderController : Controller
    {
        #region Fields and Constructor
        
        private readonly IWebHostEnvironment _env;
        private readonly HttpClient _httpClient;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public OrderController(IWebHostEnvironment env, IHttpContextAccessor httpContextAccessor)
        {
            _env = env;
            _httpContextAccessor = httpContextAccessor;
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7106/api/") // ✅ API Base URL
            };

            _httpClient.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
            {
                NoCache = true,
                NoStore = true
            };

            // ✅ Attach JWT token if available
            var token = _httpContextAccessor.HttpContext!.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", token);
            }
        }
        
        #endregion
        
        #region Helper Methods

        // Helper method to get username from JWT token
        private string GetUsernameFromToken()
        {
            // Try to get username from session
            string username = _httpContextAccessor.HttpContext?.Session.GetString("Username");
            if (!string.IsNullOrEmpty(username))
            {
                return username;
            }

            // If not in session, try to get from JWT token
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                
                // Try multiple possible claim types for username
                var usernameClaim = jwt.Claims.FirstOrDefault(c => 
                    c.Type.Equals("username", StringComparison.OrdinalIgnoreCase) || 
                    c.Type == "name" || 
                    c.Type == "unique_name" ||
                    c.Type == "email" ||
                    c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name");
                    
                if (usernameClaim != null)
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetString("Username", usernameClaim.Value);
                    return usernameClaim.Value;
                }
            }

            // If we couldn't get a valid username, return empty string
            return string.Empty;
        }
        
        private async Task LoadDropdownData()
        {
            // Add JWT token to the request
            var token = _httpContextAccessor.HttpContext?.Request.Cookies["JWToken"];
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            try
            {
                // Load users for dropdown
                var userResponse = await _httpClient.GetAsync("User");
                if (userResponse.IsSuccessStatusCode)
                {
                    var userData = await userResponse.Content.ReadAsStringAsync();
                    var users = JsonConvert.DeserializeObject<List<UserModel>>(userData);
                    ViewBag.Users = users;
                }
                else
                {
                    ViewBag.Users = new List<UserModel>();
                }
                
                // Load products for reference if needed
                var productResponse = await _httpClient.GetAsync("Product");
                if (productResponse.IsSuccessStatusCode)
                {
                    var productData = await productResponse.Content.ReadAsStringAsync();
                    var products = JsonConvert.DeserializeObject<List<ProductModel>>(productData);
                    ViewBag.Products = products;
                }
                else
                {
                    ViewBag.Products = new List<ProductModel>();
                }
            }
            catch (Exception ex)
            {
                // Log the error but don't throw to prevent page from crashing
                Console.WriteLine($"Error loading dropdown data: {ex.Message}");
                ViewBag.Users = new List<UserModel>();
                ViewBag.Products = new List<ProductModel>();
            }
        }
        
        #endregion

        #region Order Checkout
        
        // Checkout action for direct product orders
        public async Task<IActionResult> Checkout(int productId, int quantity = 1)
        {
            // Add JWT token to the request
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            // Get current user ID
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "You must be logged in to place an order.";
                return RedirectToAction("Login", "Login");
            }
            
            // Get product details
            var productResponse = await _httpClient.GetAsync($"Product/{productId}");
            if (!productResponse.IsSuccessStatusCode)
            {
                TempData["Error"] = "Product not found.";
                return RedirectToAction("Index", "Product");
            }
            
            var productData = await productResponse.Content.ReadAsStringAsync();
            var product = JsonConvert.DeserializeObject<ProductModel>(productData);
            
            if (product == null)
            {
                TempData["Error"] = "Product details could not be loaded.";
                return RedirectToAction("Index", "Product");
            }
            
            // Create a new order
            var order = new OrderModel
            {
                UserId = currentUserId,
                UserName = GetUsernameFromToken(),
                OrderDate = DateTime.Now,
                OrderName = $"Order for {product.ProductName}",
                TotalAmount = product.Price * quantity,
                Status = "Pending",
                OrderItems = new List<OrderItemModel>
                {
                    new OrderItemModel
                    {
                        ProductId = productId,
                        ProductName = product.ProductName,
                        Quantity = quantity,
                        UnitPrice = product.Price ?? 0,
                        TotalPrice = product.Price * quantity ?? 0
                    }
                }
            };
            
            // Serialize the order to JSON
            var orderJson = JsonConvert.SerializeObject(order);
            var content = new StringContent(orderJson, Encoding.UTF8, "application/json");
            
            // Create the order via API
            var response = await _httpClient.PostAsync("Order", content);
            
            // If order creation was successful, add the order items
            if (response.IsSuccessStatusCode)
            {
                var orderResult = await response.Content.ReadAsStringAsync();
                var createdOrder = JsonConvert.DeserializeObject<OrderModel>(orderResult);
                
                if (createdOrder != null && createdOrder.OrderId > 0)
                {
                    // Create order item
                    var orderItem = new OrderItemModel
                    {
                        OrderId = createdOrder.OrderId,
                        ProductId = productId,
                        ProductName = product.ProductName,
                        Quantity = quantity,
                        UnitPrice = product.Price,
                        TotalPrice = product.Price * quantity
                    };
                    
                    // Serialize the order item to JSON
                    var orderItemJson = JsonConvert.SerializeObject(orderItem);
                    var orderItemContent = new StringContent(orderItemJson, Encoding.UTF8, "application/json");
                    
                    // Add the order item via API
                    var orderItemResponse = await _httpClient.PostAsync($"Order/{createdOrder.OrderId}/items", orderItemContent);
                    
                    if (!orderItemResponse.IsSuccessStatusCode)
                    {
                        // Log the error but continue since the order was created
                        Console.WriteLine($"Failed to add order item. Status: {orderItemResponse.StatusCode}");
                    }
                }
            }
            
            if (!response.IsSuccessStatusCode)
            {
                TempData["Error"] = $"Failed to create order. Status: {response.StatusCode}";
                return RedirectToAction("Index", "Product");
            }
            
            TempData["Success"] = "Order created successfully!";
            return RedirectToAction("Index", "Order");
        }
        
        #endregion

        #region Order Listing
        
        // ✅ Get All Orders
        public async Task<IActionResult> Index()
        {
            // Check if we have a JWT token but no user ID
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
                if (!string.IsNullOrEmpty(token))
                {
                    // We have a token but no user ID - try to extract user info from token
                    var handler = new JwtSecurityTokenHandler();
                    var jwt = handler.ReadJwtToken(token);
                    
                    var userIdClaim = jwt.Claims.FirstOrDefault(c => 
                        (c != null && c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase)) || 
                        (c != null && c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase)) || 
                        (c != null && c.Type == "sub") || 
                        (c != null && c.Type == "id") || 
                        (c != null && c.Type == "nameid") ||
                        (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"));
                        
                    if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId))
                    {
                        // Found user ID in token, store it in session
                        if (_httpContextAccessor.HttpContext != null)
                        {
                            _httpContextAccessor.HttpContext.Session.SetInt32("UserId", parsedUserId);
                        }
                    }
                    
                    // Ensure user role is set in session
                    EnsureUserRoleFromToken(token);
                }
            }
            
            // Ensure user role is set if we have a token
            var jwtToken = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(jwtToken) && string.IsNullOrEmpty(HttpContext.Session.GetString("UserRole")))
            {
                EnsureUserRoleFromToken(jwtToken);
            }
            
            var orders = await FetchOrders();
            return View(orders);
        }

        private async Task<List<OrderModel>> FetchOrders()
        {
            try
            {
                // Add JWT token to ensure it's included in the request
                var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
                if (!string.IsNullOrEmpty(token))
                {
                    _httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
                }

                // Check if user is admin
                var isAdmin = HttpContext.Session.GetString("UserRole") == "Admin";
                
                // Only admins can see all orders, others see only their own
                string url = isAdmin ? "Order" : "Order?userOnly=true";
                
                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    TempData["Error"] = $"Failed to fetch orders. Status: {response.StatusCode}. Details: {errorContent}";
                    return new List<OrderModel>();
                }

                var json = await response.Content.ReadAsStringAsync();
                var orders = JsonConvert.DeserializeObject<List<OrderModel>>(json) ?? new List<OrderModel>();
                
                // Ensure TotalAmount is properly formatted and Status is set
                foreach (var order in orders)
                {
                    if (order.TotalAmount.HasValue)
                    {
                        // Ensure proper decimal formatting
                        order.TotalAmount = Math.Round(order.TotalAmount.Value, 2);
                    }
                    
                    // Set default status if null to prevent SQL errors
                    if (string.IsNullOrEmpty(order.Status))
                    {
                        order.Status = "Pending";
                    }
                }
                
                return orders;
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred while fetching orders: {ex.Message}";
                return new List<OrderModel>();
            }
        }
        
        #endregion

        #region Order Details
        
        // ✅ Get Order Details
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            // Add JWT token to the request
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
            
            // Get current user ID
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "User session expired or is invalid. Please log in again.";
                return RedirectToAction("Login", "Login");
            }
            
            // Get order details
            var response = await _httpClient.GetAsync($"Order/{id}");
            if (!response.IsSuccessStatusCode)
            {
                TempData["Error"] = $"Failed to retrieve order details. Status: {response.StatusCode}";
                return RedirectToAction("Index");
            }
            
            var orderJson = await response.Content.ReadAsStringAsync();
            var order = JsonConvert.DeserializeObject<OrderModel>(orderJson);
            
            if (order == null)
            {
                TempData["Error"] = "Order not found.";
                return RedirectToAction("Index");
            }
            
            // Get order items
            var itemsResponse = await _httpClient.GetAsync($"Order/{id}/items");
            if (itemsResponse.IsSuccessStatusCode)
            {
                var itemsJson = await itemsResponse.Content.ReadAsStringAsync();
                var orderItems = JsonConvert.DeserializeObject<List<OrderItemModel>>(itemsJson);
                
                if (orderItems != null)
                {
                    order.OrderItems = orderItems;
                }
            }
            
            // Check if user has permission to edit this order
            var userRole = HttpContext?.Session?.GetString("UserRole") ?? "";
            bool isAdmin = userRole == "Admin";
            bool isShopkeeper = userRole == "Shopkeeper";
            
            // Admin can edit any order, Shopkeeper can edit any order, regular users can only edit their own orders
            if (!(isAdmin || isShopkeeper) && order.UserId != currentUserId)
            {
                TempData["Error"] = "You do not have permission to view this order.";
                return RedirectToAction("Index");
            }
            
            return View(order);
        }
        
        #endregion

        #region Order Creation and Editing
        
        // ✅ Add or Edit Order
        public async Task<IActionResult> AddEdit(int? id, int? productId = null)
        {
            // Ensure user role is set in session
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token) && string.IsNullOrEmpty(HttpContext.Session.GetString("UserRole")))
            {
                EnsureUserRoleFromToken(token);
            }
            
            // Load dropdown data
            await LoadDropdownData();
            
            var currentUserRole = HttpContext.Session.GetString("UserRole") ?? "";
        
            // Anyone with an account can add new orders
            if (id == null || id == 0)
            {
                if (string.IsNullOrEmpty(currentUserRole))
                {
                    TempData["Error"] = "You must be logged in to add new orders.";
                    return RedirectToAction("Login", "Account");
                }
        
                var model = new OrderModel();
        
                // Try to get UserId from session first (more reliable)
                var userIdFromSession = HttpContext.Session.GetInt32("UserId");
                if (userIdFromSession.HasValue && userIdFromSession.Value > 0)
                {
                    model.UserId = userIdFromSession.Value;
                    model.UserName = HttpContext.Session.GetString("UserName") ?? "";
                }
                else
                {
                    // Check if we have a JWT token but no user ID
                    var jwtToken = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
                    if (!string.IsNullOrEmpty(jwtToken))
                    {
                        // We have a token but no user ID - try to extract user info from token
                        var handler = new JwtSecurityTokenHandler();
                        var jwt = handler.ReadJwtToken(jwtToken);
                        
                        var userIdClaim = jwt?.Claims?.FirstOrDefault(c => 
                            (c != null) && (
                            c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase) || 
                            c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase) || 
                            c.Type == "sub" || 
                            c.Type == "id" || 
                            c.Type == "nameid" ||
                            c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"));
                            
                        if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId) && _httpContextAccessor.HttpContext != null)
                        {
                            // Found user ID in token, store it in session
                            _httpContextAccessor.HttpContext.Session.SetInt32("UserId", parsedUserId);
                            model.UserId = parsedUserId;
                        }
                    }
                }
                
                // If productId is provided, pre-populate order with product information
                if (productId.HasValue && productId.Value > 0)
                {
                    try
                    {
                        var productResponse = await _httpClient.GetAsync($"Product/{productId.Value}");
                        if (productResponse.IsSuccessStatusCode)
                        {
                            var productData = await productResponse.Content.ReadAsStringAsync();
                            var product = JsonConvert.DeserializeObject<ProductModel>(productData);
                            
                            if (product != null)
                            {
                                // Pre-populate order with product information
                                model.OrderName = $"Order for {product.ProductName}";
                                model.TotalAmount = product.Price ?? 0;
                                // You could add more product-specific information here
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error loading product data: {ex.Message}");
                    }
                }
                
                // Fallback to JWT extraction if session doesn't have UserId
                if (model.UserId == 0)
                {
                    // Fallback to JWT extraction if session doesn't have UserId
                    var jwtToken = HttpContext.Session.GetString("JWToken");
                    if (!string.IsNullOrEmpty(jwtToken))
                    {
                        var handler = new JwtSecurityTokenHandler();
                        var jwt = handler.ReadJwtToken(token);
        
                        // Try multiple possible claim types for user ID
                        var userIdClaim = jwt.Claims.FirstOrDefault(c => 
                            (c != null && c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase)) || 
                            (c != null && c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase)) || 
                            (c != null && c.Type == "sub") || 
                            (c != null && c.Type == "id") || 
                            (c != null && c.Type == "nameid") ||
                            (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"));
                        
                        var userNameClaim = jwt.Claims.FirstOrDefault(c => 
                            (c != null && c.Type == "UserName") || 
                            (c != null && c.Type == "unique_name") || 
                            (c != null && c.Type == "name") ||
                            (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"));
        
                        if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId))
                        {
                            model.UserId = parsedUserId;
                        }
                        else
                        {
                            // Log the available claims for debugging
                            var availableClaims = string.Join(", ", jwt.Claims.Select(c => $"{c.Type}:{c.Value}"));
                            System.Diagnostics.Debug.WriteLine($"Available claims: {availableClaims}");
                            
                            // If we can't get the user ID from the token, implement a better fallback mechanism
                        model.UserId = HttpContext.Session.GetInt32("UserId") ?? 0;
                        
                        // Try to get user ID from other claims if available
                        if (model.UserId == 0)
                        {
                            var altIdClaim = jwt.Claims.FirstOrDefault(c => 
                                (c != null && c.Type.Contains("identitycore")) || 
                                (c != null && c.Type.Contains("identity/claims")));
                                
                            if (altIdClaim != null && int.TryParse(altIdClaim.Value, out int altUserId))
                            {
                                model.UserId = altUserId;
                            }
                            else
                            {
                                TempData["Error"] = "Unable to determine user ID from token or session.";
                                return RedirectToAction("Index");
                            }
                        }
                        }
        
                        if (userNameClaim != null)
                        {
                            model.UserName = userNameClaim.Value;
                        }
                    }
                    else
                    {
                        TempData["Error"] = "You must be logged in to create an order.";
                        return RedirectToAction("Index");
                    }
                }
        
                return View(model);
            }
        
            // Editing existing order
            // Get current user ID for ownership verification
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "You must be logged in to edit an order.";
                return RedirectToAction("Login", "Account");
            }

            var response = await _httpClient.GetAsync($"Order/{id}");
            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                TempData["Error"] = $"Failed to fetch order: {errorContent}";
                return RedirectToAction("Index");
            }
        
            var json = await response.Content.ReadAsStringAsync();
            var order = JsonConvert.DeserializeObject<OrderModel>(json);
            
            // Verify that the order belongs to the current user (unless admin/shopkeeper)
            var userRole = HttpContext?.Session?.GetString("UserRole") ?? "";
            bool isAdminOrShopkeeper = userRole == "Admin" || userRole == "Shopkeeper";
            
            if (!isAdminOrShopkeeper && order?.UserId != currentUserId)
            {
                TempData["Error"] = "You do not have permission to edit this order.";
                return RedirectToAction("Index");
            }
        
            return View(order);
        }

        // ✅ Save Order (Create or Update)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveOrder(OrderModel model)
        {
            // Get current user ID for ownership verification
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "You must be logged in to save an order.";
                return RedirectToAction("Login", "Account");
            }
            // Get user role from session
            string currentUserRole = HttpContext.Session.GetString("UserRole") ?? "";
            bool isAdmin = currentUserRole == "Admin";
            bool isShopkeeper = currentUserRole == "Shopkeeper";

            // Anyone with an account can save orders
            if (string.IsNullOrEmpty(currentUserRole))
            {
                TempData["Error"] = "You must be logged in to save orders.";
                return RedirectToAction("Login", "Account");
            }

            // Ensure required fields are set before validation
            // Set OrderDate if not provided
            if (model.OrderDate == DateTime.MinValue)
                model.OrderDate = DateTime.Now;
                
            // Set default status if not provided
            if (string.IsNullOrEmpty(model.Status))
                model.Status = "Pending";

            // Get current user ID from session (most reliable source)
            var userIdFromSession = HttpContext.Session.GetInt32("UserId");
            if (userIdFromSession.HasValue && userIdFromSession.Value > 0)
            {
                model.UserId = userIdFromSession.Value;
                model.UserName = HttpContext.Session.GetString("UserName") ?? "";
            }
            else
            {
                // Fallback to JWT token if session doesn't have user ID
                var token = HttpContext.Session.GetString("JWToken");
                if (!string.IsNullOrEmpty(token))
                {
                    var handler = new JwtSecurityTokenHandler();
                    var jwt = handler.ReadJwtToken(token);

                    var userIdClaim = jwt.Claims.FirstOrDefault(c => 
                        (c != null && c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase)) || 
                        (c != null && c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase)) || 
                        (c != null && c.Type == "sub") || 
                        (c != null && c.Type == "id") || 
                        (c != null && c.Type == "nameid") ||
                        (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"));
                    
                    var userNameClaim = jwt.Claims.FirstOrDefault(c => 
                        (c != null && c.Type == "UserName") || 
                        (c != null && c.Type == "unique_name") || 
                        (c != null && c.Type == "name") ||
                        (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name"));
                    
                    if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId))
                    {
                        model.UserId = parsedUserId;
                        if (userNameClaim != null)
                        {
                            model.UserName = userNameClaim.Value;
                        }
                    }
                    else
                    {
                        // Try to get user ID from other claims if available
                        var altIdClaim = jwt.Claims.FirstOrDefault(c => 
                            (c != null && c.Type.Contains("identitycore")) || 
                            (c != null && c.Type.Contains("identity/claims")));
                            
                        if (altIdClaim != null && int.TryParse(altIdClaim.Value, out int altUserId))
                        {
                            model.UserId = altUserId;
                        }
                    }
                }
            }
            
            // If we still don't have a user ID, check if the user exists in the database
            if (model.UserId == 0 && !string.IsNullOrEmpty(model.UserName))
            {
                // Try to find the user by name
                var users = ViewBag.Users as List<UserModel>;
                if (users != null)
                {
                    var existingUser = users.FirstOrDefault(u => 
                        u.UserName != null && 
                        u.UserName.Equals(model.UserName, StringComparison.OrdinalIgnoreCase));
                    
                    if (existingUser != null)
                    {
                        model.UserId = existingUser.UserId;
                    }
                }
            }

            // Validate required fields
            if (string.IsNullOrEmpty(model.OrderName))
                ModelState.AddModelError("OrderName", "Order Name is required");
            
            if (model.TotalAmount <= 0)
                ModelState.AddModelError("TotalAmount", "Total Amount must be greater than zero");

            if (model.UserId == 0)
                ModelState.AddModelError("UserId", "User ID is required.");

            // Load dropdown data for the view in case we need to return to it
            await LoadDropdownData();

            if (!ModelState.IsValid)
            {
                return View("AddEdit", model);
            }
            
            // Double-check required fields before proceeding
            if (model.UserId <= 0 || string.IsNullOrEmpty(model.OrderName) || 
                model.OrderDate == DateTime.MinValue || model.TotalAmount <= 0)
            {
                TempData["Error"] = "Please ensure all required fields are filled correctly.";
                return View("AddEdit", model);
            }

            // We'll handle the file upload through the API using multipart form data
            // The MVC controller should not handle file saving directly
            
            // Create a multipart form content for the API request
            var formContent = new MultipartFormDataContent();
            
            // Add all the model properties to the form
            formContent.Add(new StringContent(model.OrderName ?? ""), "OrderName");
            formContent.Add(new StringContent(model.UserId.ToString()), "UserId");
            formContent.Add(new StringContent(model.OrderDate.ToString("o")), "OrderDate");
            formContent.Add(new StringContent(model.TotalAmount.HasValue ? model.TotalAmount.Value.ToString(CultureInfo.InvariantCulture) : "0"), "TotalAmount");
            
            if (!string.IsNullOrEmpty(model.Status))
                formContent.Add(new StringContent(model.Status), "Status");
                
            if (model.OrderId > 0)
                formContent.Add(new StringContent(model.OrderId.ToString()), "OrderId");
            
            // Add the invoice file if it exists
            if (model.InvoiceFile != null && model.InvoiceFile.Length > 0)
            {
                var fileContent = new StreamContent(model.InvoiceFile.OpenReadStream());
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(model.InvoiceFile.ContentType);
                formContent.Add(fileContent, "InvoiceFile", model.InvoiceFile.FileName);
            }
            
            // Add project images if they exist
            var projectImages = Request.Form.Files.GetFiles("ProjectImages");
            if (projectImages != null && projectImages.Count > 0)
            {
                for (int i = 0; i < projectImages.Count; i++)
                {
                    var image = projectImages[i];
                    if (image.Length > 0)
                    {
                        var imageContent = new StreamContent(image.OpenReadStream());
                        imageContent.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
                        formContent.Add(imageContent, $"ProjectImages[{i}]", image.FileName);
                    }
                }
            }
            else if (!string.IsNullOrEmpty(model.InvoicePath))
            {
                // If we have an existing path but no new file, preserve the path
                formContent.Add(new StringContent(model.InvoicePath), "InvoicePath");
            }

            // Check if user exists before creating order
            if (model.UserId == 0)
            {
                // If we still don't have a user ID, we need to create a user or show an error
                TempData["Error"] = "Cannot create order: No valid user found or selected.";
                return View("AddEdit", model);
            }
            
            // Verify ownership when editing an existing order (unless admin/shopkeeper)
            if (model.OrderId > 0 && currentUserRole != "Admin" && currentUserRole != "Shopkeeper")
            {
                try
                {
                    var existingOrderResponse = await _httpClient.GetAsync($"Order/{model.OrderId}");
                    if (existingOrderResponse.IsSuccessStatusCode)
                    {
                        var existingOrderJson = await existingOrderResponse.Content.ReadAsStringAsync();
                        var existingOrder = JsonConvert.DeserializeObject<OrderModel>(existingOrderJson);
                        
                        if (existingOrder != null && existingOrder.UserId != currentUserId)
                        {
                            TempData["Error"] = "You do not have permission to edit this order.";
                            return RedirectToAction("Index");
                        }
                    }
                    else
                    {
                        TempData["Error"] = "Could not verify order ownership. Please try again.";
                        return View("AddEdit", model);
                    }
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Error verifying order ownership: {ex.Message}";
                    return View("AddEdit", model);
                }
            }
            
            // 📨 Send to API using MultipartFormDataContent for file upload
            try
            {
                HttpResponseMessage response = model.OrderId == 0
                    ? await _httpClient.PostAsync("Order", formContent)
                    : await _httpClient.PutAsync($"Order/{model.OrderId}", formContent);

                var responseText = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    // Log the error details for debugging
                    System.Diagnostics.Debug.WriteLine($"Order API Error: {responseText}");
                    
                    // Check for specific error conditions
                    if (responseText.Contains("user", StringComparison.OrdinalIgnoreCase))
                    {
                        TempData["Error"] = "Failed to save order: User validation error. Please ensure the user exists.";
                    }
                    else
                    {
                        TempData["Error"] = $"Failed to save order. Status: {response.StatusCode} | Response: {responseText}";
                    }
                    return View("AddEdit", model);
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred while saving the order: {ex.Message}";
                return View("AddEdit", model);
            }

            TempData["Success"] = "Order saved successfully!";
            return RedirectToAction(nameof(Index));
        }
        
        #endregion

        #region Helper Methods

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
                    (c != null && c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase)) || 
                    (c != null && c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase)) || 
                    (c != null && c.Type == "sub") || 
                    (c != null && c.Type == "id") || 
                    (c != null && c.Type == "nameid") ||
                    (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"));
                    
                if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId))
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetInt32("UserId", parsedUserId);
                    return parsedUserId;
                }
                
                // Try to get user ID from other claims if available
                var altIdClaim = jwt.Claims.FirstOrDefault(c => 
                    (c != null && c.Type.Contains("identitycore")) || 
                    (c != null && c.Type.Contains("identity/claims")));
                    
                if (altIdClaim != null && int.TryParse(altIdClaim.Value, out int altUserId))
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetInt32("UserId", altUserId);
                    return altUserId;
                }
            }

            return 0; // No valid user ID found
        }
        
        // Helper method to ensure user role is set in session from JWT token
        private void EnsureUserRoleFromToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return;
                
            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                
                // Check if role is already in session
                string? existingRole = _httpContextAccessor.HttpContext?.Session.GetString("UserRole");
                if (!string.IsNullOrEmpty(existingRole))
                    return;
                    
                // Try to extract role from token
                var roleClaim = jwt.Claims.FirstOrDefault(c => 
                    c.Type.Equals("role", StringComparison.OrdinalIgnoreCase) || 
                    c.Type.Equals("Role", StringComparison.OrdinalIgnoreCase) || 
                    c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role");
                    
                if (roleClaim != null && !string.IsNullOrEmpty(roleClaim.Value) && _httpContextAccessor.HttpContext != null)
                {
                    // Store role in session
                    _httpContextAccessor.HttpContext.Session.SetString("UserRole", roleClaim.Value);
                    System.Diagnostics.Debug.WriteLine($"Set user role from token: {roleClaim.Value}");
                }
                else if (_httpContextAccessor.HttpContext != null)
                {
                    // Default to User role if not found
                    _httpContextAccessor.HttpContext.Session.SetString("UserRole", "User");
                    System.Diagnostics.Debug.WriteLine("Set default user role: User");
                }
            }
            catch (Exception ex)
            {
                // Log the exception
                System.Diagnostics.Debug.WriteLine($"Error extracting role from JWT: {ex.Message}");
            }
        }

        #endregion

        #region Order Deletion
        
        // ✅ Delete Order
        public async Task<IActionResult> Delete(int id)
        {
            // Ensure user role is set in session
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token) && string.IsNullOrEmpty(HttpContext.Session.GetString("UserRole")))
            {
                EnsureUserRoleFromToken(token);
            }
            
            // Get current user ID for ownership verification
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "You must be logged in to delete an order.";
                return RedirectToAction("Login", "Account");
            }
            
            var role = HttpContext.Session.GetString("UserRole");
            
            // Regular users can only delete their own orders
            if (string.IsNullOrEmpty(role))
            {
                // Regular users can only delete their own orders
                try
                {
                    var orderResponse = await _httpClient.GetAsync($"Order/{id}");
                    if (orderResponse.IsSuccessStatusCode)
                    {
                        var orderJson = await orderResponse.Content.ReadAsStringAsync();
                        var order = JsonConvert.DeserializeObject<OrderModel>(orderJson);
                        
                        if (order != null && order.UserId != currentUserId)
                        {
                            TempData["Error"] = "You do not have permission to delete this order.";
                            return RedirectToAction("Index");
                        }
                    }
                    else
                    {
                        TempData["Error"] = "Could not verify order ownership. Please try again.";
                        return RedirectToAction("Index");
                    }
                }
                catch (Exception ex)
                {
                    TempData["Error"] = $"Error verifying order ownership: {ex.Message}";
                    return RedirectToAction("Index");
                }
            }

            var response = await _httpClient.DeleteAsync($"Order/{id}");

            if (response.IsSuccessStatusCode)
                TempData["Success"] = "Order deleted successfully!";
            else
                TempData["Error"] = "Failed to delete order.";

            return RedirectToAction(nameof(Index));
        }
        
        #endregion
    }
}
