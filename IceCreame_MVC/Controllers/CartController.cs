using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using System.Diagnostics; // Added for debugging

namespace IceCreame_MVC.Controllers
{
    public class CartController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CartController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _client = httpClientFactory.CreateClient();
            _client.BaseAddress = new Uri("https://localhost:7106/api/");
            _httpContextAccessor = httpContextAccessor;

            // Note: AddJwtToken() is no longer called in the constructor.
        }

        // Helper method to add JWT token to requests
        private void AddJwtToken()
        {
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            // Always clear previous authorization header to be safe
            _client.DefaultRequestHeaders.Authorization = null;

            if (!string.IsNullOrEmpty(token))
            {
                _client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
            }
        }
        
        // Helper method to get current user ID from session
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
                    c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name" ||
                    c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress");
                    
                if (usernameClaim != null)
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetString("Username", usernameClaim.Value);
                    return usernameClaim.Value;
                }
                
                // Also ensure user role is set in session
                EnsureUserRoleFromToken(token);
            }

            // If we couldn't get a valid username, try to get user ID and fetch username from API
            int userId = GetCurrentUserId();
            if (userId > 0)
            {
                // Try to get user data from API
                var userResponse = _client.GetAsync($"User/{userId}").Result;
                if (userResponse.IsSuccessStatusCode)
                {
                    var userData = userResponse.Content.ReadAsStringAsync().Result;
                    var user = JsonConvert.DeserializeObject<UserModel>(userData);
                    if (user != null && !string.IsNullOrEmpty(user.UserName))
                    {
                        // Store in session for future use
                        _httpContextAccessor.HttpContext?.Session.SetString("Username", user.UserName);
                        
                        // Also store user role if available
                        if (!string.IsNullOrEmpty(user.Role) && string.IsNullOrEmpty(_httpContextAccessor.HttpContext?.Session.GetString("UserRole")))
                        {
                            _httpContextAccessor.HttpContext?.Session.SetString("UserRole", user.Role);
                        }
                        
                        return user.UserName;
                    }
                }
            }
            
            // If all else fails, return a placeholder
            return "User";
        }
        
        // Helper method to ensure user role is set in session from JWT token
        private void EnsureUserRoleFromToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return;
                
            try
            {
                // Check if role is already in session
                string existingRole = _httpContextAccessor.HttpContext?.Session.GetString("UserRole");
                if (!string.IsNullOrEmpty(existingRole))
                    return;
                    
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                
                // Try to extract role from token
                var roleClaim = jwt.Claims.FirstOrDefault(c => 
                    c.Type.Equals("role", StringComparison.OrdinalIgnoreCase) || 
                    c.Type.Equals("Role", StringComparison.OrdinalIgnoreCase) || 
                    c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role");
                    
                if (roleClaim != null && !string.IsNullOrEmpty(roleClaim.Value))
                {
                    // Store role in session
                    if (_httpContextAccessor.HttpContext != null)
                    {
                        _httpContextAccessor.HttpContext.Session.SetString("UserRole", roleClaim.Value);
                        Debug.WriteLine($"Set user role from token: {roleClaim.Value}");
                    }
                }
                else
                {
                    // Default to User role if not found
                    if (_httpContextAccessor.HttpContext != null)
                    {
                        _httpContextAccessor.HttpContext.Session.SetString("UserRole", "User");
                        Debug.WriteLine("Set default user role: User");
                    }
                }
            }
            catch (Exception ex)
            {
                // Log the exception
                Debug.WriteLine($"Error extracting role from JWT: {ex.Message}");
            }
        }

        public async Task<IActionResult> Index()
        {
            // Call AddJwtToken at the beginning of the action
            AddJwtToken();
            
            // Ensure user role is set in session
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token) && string.IsNullOrEmpty(HttpContext.Session.GetString("UserRole")))
            {
                EnsureUserRoleFromToken(token);
            }

            List<CartModel> carts = new();
            List<UserModel> users = new();
            List<ProductModel> products = new();

            try
            {
                // Get current user ID
                int currentUserId = GetCurrentUserId();
                if (currentUserId <= 0)
                {
                    // Check if we have a JWT token but no user ID
                    var jwtToken = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
                    if (!string.IsNullOrEmpty(jwtToken))
                    {
                        // We have a token but no user ID - try to extract user info from token
                        var handler = new JwtSecurityTokenHandler();
                        var jwt = handler.ReadJwtToken(jwtToken);
                        
                        var userIdClaim = jwt?.Claims?.FirstOrDefault(c => 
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
                            currentUserId = parsedUserId;
                        }
                        else
                        {
                            TempData["Error"] = "User session expired or is invalid. Please log in again.";
                            return RedirectToAction("Login", "Login");
                        }
                    }
                    else
                    {
                        TempData["Error"] = "User session expired or is invalid. Please log in again.";
                        return RedirectToAction("Login", "Login");
                    }
                }

                var userResponse = await _client.GetAsync("User");
                var productResponse = await _client.GetAsync("Product");

                if (userResponse.IsSuccessStatusCode)
                {
                    var userData = await userResponse.Content.ReadAsStringAsync();
                    users = JsonConvert.DeserializeObject<List<UserModel>>(userData) ?? new List<UserModel>();
                }

                if (productResponse.IsSuccessStatusCode)
                {
                    var productData = await productResponse.Content.ReadAsStringAsync();
                    products = JsonConvert.DeserializeObject<List<ProductModel>>(productData) ?? new List<ProductModel>();
                }

                // Get cart data - only for current user
                var cartResponse = await _client.GetAsync($"Cart?userOnly=true");
                if (cartResponse.IsSuccessStatusCode)
                {
                    var cartData = await cartResponse.Content.ReadAsStringAsync();
                    carts = JsonConvert.DeserializeObject<List<CartModel>>(cartData)!;

                    // Get username from token
                    string currentUsername = GetUsernameFromToken();
                    
                    foreach (var cart in carts)
                    {
                        // Use the username from token if it's the current user's cart item
                        if (cart.UserId == currentUserId)
                        {
                            cart.UserName = currentUsername;
                        }
                        else
                        {
                            var user = users.FirstOrDefault(u => u.UserId == cart.UserId);
                            cart.UserName = user?.UserName ?? "User " + cart.UserId;
                        }

                        var product = products.FirstOrDefault(p => p.ProductId == cart.ProductId);
                        cart.ProductName = product?.ProductName ?? "Unknown Product";
                    }
                }
                else
                {
                    // Handle cases where fetching the cart fails
                    TempData["Error"] = $"Could not load cart. Status: {cartResponse.StatusCode}";
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while loading carts. " + ex.Message;
            }

            return View(carts);
        }
        
        // Create order from all cart items
        [HttpGet]
        public async Task<IActionResult> CreateOrderFromCart()
        {
            // Call AddJwtToken at the beginning of the action
            AddJwtToken();
            
            // Get current user ID
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "User session expired or is invalid. Please log in again.";
                return RedirectToAction("Login", "Login");
            }
            
            // Get all cart items for the current user
            var cartResponse = await _client.GetAsync($"Cart?userOnly=true");
            if (!cartResponse.IsSuccessStatusCode)
            {
                TempData["Error"] = "Failed to retrieve cart items.";
                return RedirectToAction("Index");
            }
            
            var cartJson = await cartResponse.Content.ReadAsStringAsync();
            var carts = JsonConvert.DeserializeObject<List<CartModel>>(cartJson);
            
            if (carts == null || !carts.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index");
            }
            
            // Filter carts to only include the current user's items
            carts = carts.Where(c => c.UserId == currentUserId).ToList();
            
            if (!carts.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index");
            }
            
            // Calculate total amount
            decimal totalAmount = 0;
            
            // Get product details for each cart item
            foreach (var cart in carts)
            {
                var productResponse = await _client.GetAsync($"Product/{cart.ProductId}");
                if (productResponse.IsSuccessStatusCode)
                {
                    var productJson = await productResponse.Content.ReadAsStringAsync();
                    var product = JsonConvert.DeserializeObject<ProductModel>(productJson);
                    
                    if (product != null && product.Price.HasValue)
                    {
                        totalAmount += product.Price.Value * (cart.Quantity ?? 1);
                    }
                }
            }
            
            // Create order
            var order = new OrderModel
            {
                UserId = currentUserId,
                UserName = GetUsernameFromToken(),
                OrderDate = DateTime.Now,
                OrderName = $"Order from Cart ({DateTime.Now:yyyy-MM-dd HH:mm})",
                TotalAmount = totalAmount,
                Status = "Pending"
            };
            
            // Serialize the order to JSON
            var orderJson = JsonConvert.SerializeObject(order);
            var content = new StringContent(orderJson, Encoding.UTF8, "application/json");
            
            // Create the order via API
            var response = await _client.PostAsync("Order", content);
            
            // If order creation was successful, add the order items
            if (response.IsSuccessStatusCode)
            {
                var orderResult = await response.Content.ReadAsStringAsync();
                var createdOrder = JsonConvert.DeserializeObject<OrderModel>(orderResult);
                
                if (createdOrder != null && createdOrder.OrderId > 0)
                {
                    // Add each cart item as an order item
                    foreach (var cart in carts)
                    {
                        var productResponse = await _client.GetAsync($"Product/{cart.ProductId}");
                        if (productResponse.IsSuccessStatusCode)
                        {
                            var productJson = await productResponse.Content.ReadAsStringAsync();
                            var product = JsonConvert.DeserializeObject<ProductModel>(productJson);
                            
                            if (product != null)
                            {
                                // Create order item
                                var orderItem = new OrderItemModel
                                {
                                    OrderId = createdOrder.OrderId,
                                    ProductId = product.ProductId,
                                    ProductName = product.ProductName,
                                    Quantity = cart.Quantity ?? 1,
                                    UnitPrice = product.Price,
                                    TotalPrice = product.Price * (cart.Quantity ?? 1)
                                };
                                
                                // Serialize the order item to JSON
                                var orderItemJson = JsonConvert.SerializeObject(orderItem);
                                var orderItemContent = new StringContent(orderItemJson, Encoding.UTF8, "application/json");
                                
                                // Add the order item via API
                                var orderItemResponse = await _client.PostAsync($"Order/{createdOrder.OrderId}/items", orderItemContent);
                                
                                if (!orderItemResponse.IsSuccessStatusCode)
                                {
                                    // Log the error but continue since the order was created
                                    Console.WriteLine($"Failed to add order item for product {product.ProductId}. Status: {orderItemResponse.StatusCode}");
                                }
                                
                                // Delete the cart item after adding to order
                                await _client.DeleteAsync($"Cart/{cart.CartId}");
                            }
                        }
                    }
                }
                
                TempData["Success"] = "Order created successfully from all cart items!";
                TempData["OrderId"] = createdOrder?.OrderId;
                return RedirectToAction("Details", "Order", new { id = createdOrder?.OrderId });
            }
            
            TempData["Error"] = $"Failed to create order. Status: {response.StatusCode}";
            return RedirectToAction("Index");
        }
        
        // Create order from single cart item
        [HttpGet]
        public async Task<IActionResult> OrderFromCart(int cartId)
        {
            // Call AddJwtToken at the beginning of the action
            AddJwtToken();
            
            // Get current user ID
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "User session expired or is invalid. Please log in again.";
                return RedirectToAction("Login", "Login");
            }
            
            // Get cart item
            var cartResponse = await _client.GetAsync($"Cart/{cartId}");
            if (!cartResponse.IsSuccessStatusCode)
            {
                TempData["Error"] = "Cart item not found.";
                return RedirectToAction("Index");
            }
            
            var cartJson = await cartResponse.Content.ReadAsStringAsync();
            var cart = JsonConvert.DeserializeObject<CartModel>(cartJson);
            
            if (cart == null)
            {
                TempData["Error"] = "Cart item could not be loaded.";
                return RedirectToAction("Index");
            }
            
            // Verify the cart belongs to the current user
            if (cart?.UserId != currentUserId)
            {
                TempData["Error"] = "You don't have permission to order this cart item.";
                return RedirectToAction("Index");
            }
            
            // Get product details
            var productResponse = await _client.GetAsync($"Product/{cart.ProductId}");
            if (!productResponse.IsSuccessStatusCode)
            {
                TempData["Error"] = "Product not found.";
                return RedirectToAction("Index");
            }
            
            var productJson = await productResponse.Content.ReadAsStringAsync();
            var product = JsonConvert.DeserializeObject<ProductModel>(productJson);
            
            if (product == null)
            {
                TempData["Error"] = "Product details could not be loaded.";
                return RedirectToAction("Index");
            }
            
            // Create order
            var order = new OrderModel
            {
                UserId = currentUserId,
                UserName = GetUsernameFromToken(),
                OrderDate = DateTime.Now,
                OrderName = $"Order for {product.ProductName}",
                TotalAmount = product.Price * cart.Quantity,
                Status = "Pending"
            };
            
            // Serialize the order to JSON
            var orderJson = JsonConvert.SerializeObject(order);
            var content = new StringContent(orderJson, Encoding.UTF8, "application/json");
            
            // Create the order via API
            var response = await _client.PostAsync("Order", content);
            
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
                        ProductId = product.ProductId,
                        ProductName = product.ProductName,
                        Quantity = cart.Quantity ?? 1,
                        UnitPrice = product.Price,
                        TotalPrice = product.Price * (cart.Quantity ?? 1)
                    };
                    
                    // Serialize the order item to JSON
                    var orderItemJson = JsonConvert.SerializeObject(orderItem);
                    var orderItemContent = new StringContent(orderItemJson, Encoding.UTF8, "application/json");
                    
                    // Add the order item via API
                    var orderItemResponse = await _client.PostAsync($"Order/{createdOrder.OrderId}/items", orderItemContent);
                    
                    if (!orderItemResponse.IsSuccessStatusCode)
                    {
                        // Log the error but continue since the order was created
                        Console.WriteLine($"Failed to add order item. Status: {orderItemResponse.StatusCode}");
                    }
                    
                    // Delete the cart item after successful order
                    await _client.DeleteAsync($"Cart/{cartId}");
                }
                
                TempData["Success"] = "Order created successfully!";
                if (createdOrder != null)
                {
                    TempData["OrderId"] = createdOrder.OrderId;
                    return RedirectToAction("Details", "Order", new { id = createdOrder.OrderId });
                }
                return RedirectToAction("Index", "Order");
            }
            
            TempData["Error"] = $"Failed to create order. Status: {response.StatusCode}";
            return RedirectToAction("Index");
        }

        public async Task<IActionResult> AddEdit(int? id, int? productId)
    {
        // Call AddJwtToken at the beginning of the action
        AddJwtToken();
        
        // Ensure user role is set in session
        var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
        if (!string.IsNullOrEmpty(token) && string.IsNullOrEmpty(HttpContext.Session.GetString("UserRole")))
        {
            EnsureUserRoleFromToken(token);
        }

        // Get current user ID
        int currentUserId = GetCurrentUserId();
        if (currentUserId <= 0)
        {
            TempData["Error"] = "User session expired or is invalid. Please log in again.";
            return RedirectToAction("Login", "Login");
        }

        await LoadDropdownData();
        CartModel cart = new();
        cart.CreatedAt = DateTime.Now; // Set default creation date

            if (id.HasValue && id.Value > 0) // Editing existing cart item
            {
                var response = await _client.GetAsync($"Cart/{id.Value}");
                if (response.IsSuccessStatusCode)
                {
                    var cartJson = await response.Content.ReadAsStringAsync();
                    cart = JsonConvert.DeserializeObject<CartModel>(cartJson)!;
                    
                    // Verify the cart belongs to the current user
                    if (cart.UserId != currentUserId)
                    {
                        TempData["Error"] = "You don't have permission to edit this cart item.";
                        return RedirectToAction("Index");
                    }
                    
                    // Set UserName from token when editing to ensure it's correct
                    cart.UserName = GetUsernameFromToken();
                    
                    // Ensure ProductName is set when editing
                    if (string.IsNullOrEmpty(cart.ProductName) && cart.ProductId.HasValue)
                    {
                        var products = ViewBag.Products as List<ProductModel>;
                        var product = products?.FirstOrDefault(p => p.ProductId == cart.ProductId);
                        if (product != null)
                        {
                            cart.ProductName = product.ProductName;
                        }
                    }
                }
                else
                {
                    TempData["Error"] = "Failed to retrieve cart item.";
                    return RedirectToAction("Index");
                }
            }
            else // Adding new cart item
            {
                // Pre-populate with the current user's info
                cart.UserId = GetCurrentUserId();
                cart.UserName = GetUsernameFromToken();
                
                // If productId is provided, pre-populate the cart with the product
                if (productId.HasValue && productId.Value > 0)
                {
                    cart.ProductId = productId.Value;
                    
                    // Try to get product name and other details from ViewBag first
                    var products = ViewBag.Products as List<ProductModel>;
                    var product = products?.FirstOrDefault(p => p.ProductId == productId.Value);
                    
                    if (product != null)
                    {
                        cart.CartItemName = product.ProductName;
                        cart.ProductName = product.ProductName;
                    }
                    else
                    {
                        // If product not found in ViewBag, fetch it directly
                        var productResponse = await _client.GetAsync($"Product/{productId.Value}");
                        if (productResponse.IsSuccessStatusCode)
                        {
                            var productJson = await productResponse.Content.ReadAsStringAsync();
                            product = JsonConvert.DeserializeObject<ProductModel>(productJson);
                            
                            if (product != null)
                            {
                                cart.CartItemName = product.ProductName;
                                cart.ProductName = product.ProductName;
                            }
                        }
                    }
                    
                    // Set default quantity to 1
                    cart.Quantity = 1;
                }
            }

            return View(cart);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddEdit(CartModel model)
        {
            // Call AddJwtToken at the beginning of the action
            AddJwtToken();

            // Set UserId from our reliable method
            int userId = GetCurrentUserId();
            if (userId <= 0)
            {
                TempData["Error"] = "User session expired or is invalid. Please log in again.";
                return RedirectToAction("Login", "Login");
            }
            
            model.UserId = userId;
            model.UserName = GetUsernameFromToken();
            
            // If editing, verify the cart belongs to the current user
            if (model.CartId > 0)
            {
                var response = await _client.GetAsync($"Cart/{model.CartId}");
                if (response.IsSuccessStatusCode)
                {
                    var cartJson = await response.Content.ReadAsStringAsync();
                    var existingCart = JsonConvert.DeserializeObject<CartModel>(cartJson);
                    
                    if (existingCart != null && existingCart.UserId != userId)
                    {
                        TempData["Error"] = "You don't have permission to edit this cart item.";
                        return RedirectToAction("Index");
                    }
                    
                    // Preserve the ProductId if it wasn't changed or is missing
                    if (!model.ProductId.HasValue && existingCart?.ProductId.HasValue == true)
                    {
                        model.ProductId = existingCart.ProductId;
                    }
                    
                    // Preserve the CartItemName if it's not set in the model
                    if (string.IsNullOrEmpty(model.CartItemName) && existingCart != null && !string.IsNullOrEmpty(existingCart.CartItemName))
                    {
                        model.CartItemName = existingCart.CartItemName;
                    }
                }
                else
                {
                    TempData["Error"] = "Failed to retrieve cart item for verification.";
                    return RedirectToAction("Index");
                }
            }
            
            // Ensure ProductId is valid
            if (!model.ProductId.HasValue || model.ProductId <= 0)
            {
                ModelState.AddModelError("ProductId", "Please select a valid product.");
                await LoadDropdownData();
                return View(model);
            }
            
            // Always ensure CartItemName and ProductName are set
            // Try to get product name from ViewBag first
            await LoadDropdownData(); // Reload dropdown data to ensure we have the latest
            var products = ViewBag.Products as List<ProductModel>;
            var product = products?.FirstOrDefault(p => p.ProductId == model.ProductId);
            if (product != null)
            {
                // Only set if empty to preserve any custom names
                if (string.IsNullOrEmpty(model.CartItemName))
                {
                    model.CartItemName = product.ProductName;
                }
                
                // Always update ProductName to match the selected product
                model.ProductName = product.ProductName;
            }
            else
            {
                // Load product data if not available in ViewBag
                var productResponse = await _client.GetAsync($"Product/{model.ProductId}");
                if (productResponse.IsSuccessStatusCode)
                {
                    var productJson = await productResponse.Content.ReadAsStringAsync();
                    var productModel = JsonConvert.DeserializeObject<ProductModel>(productJson);
                    if (productModel != null)
                    {
                        // Only set if empty to preserve any custom names
                        if (string.IsNullOrEmpty(model.CartItemName))
                        {
                            model.CartItemName = productModel.ProductName;
                        }
                        
                        // Always update ProductName to match the selected product
                        model.ProductName = productModel.ProductName;
                    }
                }
                else
                {
                    ModelState.AddModelError("", "Could not retrieve product information. Please try again.");
                    await LoadDropdownData();
                    return View(model);
                }
            }
            
            // If still empty, use a default name
            if (string.IsNullOrEmpty(model.CartItemName))
            {
                model.CartItemName = $"Cart Item {DateTime.Now.ToString("yyyyMMddHHmmss")}";
            }
            
            if (string.IsNullOrEmpty(model.ProductName))
            {
                model.ProductName = model.CartItemName;
            }
            
            // Set CreatedAt if not provided
            if (model.CreatedAt == null || model.CreatedAt == DateTime.MinValue)
            {
                model.CreatedAt = DateTime.Now;
            }
            
            // Ensure quantity is valid
            if (model.Quantity <= 0)
            {
                model.Quantity = 1; // Default to 1 if invalid
            }

            // Ensure ModelState is valid *after* setting the UserId and other required fields
            if (!ModelState.IsValid)
            {
                await LoadDropdownData();
                return View(model);
            }

            try
            {
                // Check if the product already exists in the user's cart
                if (model.CartId == 0) // Only check for duplicates when adding new items
                {
                    var existingCartResponse = await _client.GetAsync($"Cart?userOnly=true");
                    if (existingCartResponse.IsSuccessStatusCode)
                    {
                        var cartData = await existingCartResponse.Content.ReadAsStringAsync();
                        var existingCarts = JsonConvert.DeserializeObject<List<CartModel>>(cartData);
                        
                        // Look for an existing cart item with the same product
                        var existingCartItem = existingCarts?.FirstOrDefault(c => c.ProductId == model.ProductId);
                        
                        if (existingCartItem != null)
                        {
                            // Update the quantity of the existing item instead of creating a new one
                            existingCartItem.Quantity = (existingCartItem.Quantity ?? 0) + (model.Quantity ?? 1);

                            var updateJsonData = JsonConvert.SerializeObject(existingCartItem);
                            var updateContent = new StringContent(updateJsonData, Encoding.UTF8, "application/json");

                            // Rename 'response' to 'updateResponse' to avoid CS0136 error
                            var updateResponse = await _client.PutAsync($"Cart/{existingCartItem.CartId}", updateContent);

                            if (updateResponse.IsSuccessStatusCode)
                            {
                                TempData["Success"] = "Product quantity updated in your cart.";
                                return RedirectToAction("Index");
                            }

                            TempData["Error"] = $"Failed to update cart item. Status: {updateResponse.StatusCode}";
                            return View(model);
                        }
                    }
                }
                
                var jsonData = JsonConvert.SerializeObject(model);
                var content = new StringContent(jsonData, Encoding.UTF8, "application/json");

                HttpResponseMessage response;

                if (model.CartId == 0)
                {
                    response = await _client.PostAsync("Cart", content);
                }
                else
                {
                    response = await _client.PutAsync($"Cart/{model.CartId}", content);
                }

                if (response.IsSuccessStatusCode)
                {
                    return RedirectToAction("Index");
                }

                TempData["Error"] = $"Failed to save the cart item. Status: {response.StatusCode}";
            }
            catch (Exception ex)
            {
                TempData["Error"] = "An error occurred while saving the cart. " + ex.Message;
            }

            await LoadDropdownData();
            return View(model);
        }

        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                // Add JWT token to the request
                AddJwtToken();

                // Get current user ID
                int currentUserId = GetCurrentUserId();
                if (currentUserId <= 0)
                {
                    TempData["Error"] = "User session expired or is invalid. Please log in again.";
                    return RedirectToAction("Login", "Login");
                }

                // Get the cart item to check ownership
                var response = await _client.GetAsync($"Cart/{id}");
                if (response.IsSuccessStatusCode)
                {
                    var cartData = await response.Content.ReadAsStringAsync();
                    var cart = JsonConvert.DeserializeObject<CartModel>(cartData);

                    // Check if the current user owns this cart item or is an admin/shopkeeper
                    string userRole = GetUserRoleFromToken();
                    bool isAdmin = userRole.Equals("Admin", StringComparison.OrdinalIgnoreCase);
                    bool isShopkeeper = userRole.Equals("Shopkeeper", StringComparison.OrdinalIgnoreCase);

                    if (cart != null && (cart.UserId == currentUserId || isAdmin || isShopkeeper))
                    {
                        // User owns this cart item or is an admin/shopkeeper, proceed with deletion
                        var deleteResponse = await _client.DeleteAsync($"Cart/{id}");
                        if (deleteResponse.IsSuccessStatusCode)
                        {
                            TempData["Success"] = "Cart item deleted successfully.";
                        }
                        else
                        {
                            TempData["Error"] = "Failed to delete cart item: " + await deleteResponse.Content.ReadAsStringAsync();
                        }
                    }
                    else
                    {
                        // User doesn't own this cart item and is not an admin/shopkeeper
                        TempData["Error"] = "You don't have permission to delete this cart item.";
                    }
                }
                else
                {
                    TempData["Error"] = "Cart item not found: " + await response.Content.ReadAsStringAsync();
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task LoadDropdownData()
        {
            AddJwtToken(); // Also needed here for the helper method

            // Load products for dropdown
            var productResponse = await _client.GetAsync("Product");
            if (productResponse.IsSuccessStatusCode)
            {
                var productsJson = await productResponse.Content.ReadAsStringAsync();
                var products = JsonConvert.DeserializeObject<List<ProductModel>>(productsJson);
                // Sort products by name for better user experience
                ViewBag.Products = products?.OrderBy(p => p.ProductName).ToList() ?? new List<ProductModel>();
            }
            else
            {
                ViewBag.Products = new List<ProductModel>();
            }
            
            // Load users for reference (needed for username fallback)
            var userResponse = await _client.GetAsync("User");
            if (userResponse.IsSuccessStatusCode)
            {
                var usersJson = await userResponse.Content.ReadAsStringAsync();
                ViewBag.Users = JsonConvert.DeserializeObject<List<UserModel>>(usersJson);
            }
            else
            {
                ViewBag.Users = new List<UserModel>();
            }
        }

        public async Task<IActionResult> OrderFromCart()
        {
            // Add JWT token to the request
            AddJwtToken();

            // Get current user ID
            int currentUserId = GetCurrentUserId();
            if (currentUserId <= 0)
            {
                TempData["Error"] = "User session expired or is invalid. Please log in again.";
                return RedirectToAction("Login", "Login");
            }

            try
            {
                // Get cart items for the current user
                var cartResponse = await _client.GetAsync($"Cart?userOnly=true");
                if (!cartResponse.IsSuccessStatusCode)
                {
                    TempData["Error"] = $"Failed to retrieve cart items. Status: {cartResponse.StatusCode}";
                    return RedirectToAction("Index");
                }

                var cartData = await cartResponse.Content.ReadAsStringAsync();
                var carts = JsonConvert.DeserializeObject<List<CartModel>>(cartData)!;

                if (carts == null || !carts.Any())
                {
                    TempData["Error"] = "Your cart is empty. Add items before creating an order.";
                    return RedirectToAction("Index");
                }

                // Create a new order from cart items
                var order = new OrderModel
                {
                    UserId = currentUserId,
                    UserName = GetUsernameFromToken(),
                    OrderDate = DateTime.Now,
                    OrderName = $"Order from cart - {DateTime.Now.ToString("yyyy-MM-dd HH:mm")}",
                    TotalAmount = 0, // Price field removed from Cart model
                    Status = "Pending"
                };

                // Create a multipart form content for the API request
                var formContent = new MultipartFormDataContent();
                
                // Add all the order properties to the form
                formContent.Add(new StringContent(order.OrderName ?? ""), "OrderName");
                formContent.Add(new StringContent(order.UserId.ToString()), "UserId");
                formContent.Add(new StringContent(order.OrderDate.ToString("o")), "OrderDate");
                formContent.Add(new StringContent(order.TotalAmount.HasValue ? order.TotalAmount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "0"), "TotalAmount");
                formContent.Add(new StringContent(order.Status ?? "Pending"), "Status");

                // Create the order via API
                var response = await _client.PostAsync("Orders", formContent);
                
                if (!response.IsSuccessStatusCode)
                {
                    TempData["Error"] = $"Failed to create order. Status: {response.StatusCode}";
                    return RedirectToAction("Index");
                }

                // Order created successfully, now clear the cart items
                bool allDeleted = true;
                foreach (var cartItem in carts)
                {
                    var deleteResponse = await _client.DeleteAsync($"Cart/{cartItem.CartId}");
                    if (!deleteResponse.IsSuccessStatusCode)
                    {
                        allDeleted = false;
                    }
                }

                if (!allDeleted)
                {
                    TempData["Warning"] = "Order created successfully, but some cart items could not be removed.";
                }
                else
                {
                    TempData["Success"] = "Order created successfully and cart cleared.";
                }

                return RedirectToAction("Index", "Order");
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred while creating the order: {ex.Message}";
                return RedirectToAction("Index");
            }
        }



        // Helper method to get user role from JWT token
        private string GetUserRoleFromToken()
        {
            // Try to get role from session
            string? userRole = _httpContextAccessor.HttpContext?.Session.GetString("UserRole");
            if (!string.IsNullOrEmpty(userRole))
            {
                return userRole;
            }

            // If not in session, try to get from JWT token
            var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
            if (!string.IsNullOrEmpty(token))
            {
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                
                // Try multiple possible claim types for role
                var roleClaim = jwt.Claims.FirstOrDefault(c => 
                    (c != null && c.Type.Equals("role", StringComparison.OrdinalIgnoreCase)) || 
                    (c != null && c.Type == "http://schemas.microsoft.com/ws/2008/06/identity/claims/role"));
                    
                if (roleClaim != null)
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetString("UserRole", roleClaim.Value);
                    return roleClaim.Value;
                }
            }

            // If we couldn't get a valid role, return empty string
             return "";  
         }
    }
}