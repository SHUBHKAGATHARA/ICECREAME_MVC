using IceCreame_MVC.Models;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Text;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

namespace IceCreame_MVC.Controllers
{
    public class WishListController : Controller
    {
        private readonly HttpClient _client;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public WishListController(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
        {
            _client = httpClientFactory.CreateClient();
            _client.BaseAddress = new Uri("https://localhost:7106/api/");
            _httpContextAccessor = httpContextAccessor;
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
                    c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/name");
                    
                if (usernameClaim != null)
                {
                    // Store in session for future use
                    _httpContextAccessor.HttpContext?.Session.SetString("Username", usernameClaim.Value);
                    return usernameClaim.Value;
                }
            }

            // If we couldn't get a valid username, return empty string
            return "Unknown User";
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                // Add JWT token to the request
                AddJwtToken();
                
                // Get current user ID
                int currentUserId = GetCurrentUserId();
                if (currentUserId <= 0)
                {
                    // Check if we have a JWT token but no user ID
                    var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
                    if (!string.IsNullOrEmpty(token))
                    {
                        // We have a token but no user ID - try to extract user info from token
                        var handler = new JwtSecurityTokenHandler();
                        var jwt = handler.ReadJwtToken(token);
                        
                        var userIdClaim = jwt?.Claims?.FirstOrDefault(c => 
                            (c != null && c.Type != null && (c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase) || c.Type.Equals("UserId", StringComparison.OrdinalIgnoreCase))) || 
                            c?.Type == "sub" || 
                            c?.Type == "id" || 
                            c?.Type == "nameid" ||
                            c?.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier");
                            
                        if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId) && _httpContextAccessor.HttpContext != null)
                        {
                            // Found user ID in token, store it in session
                            _httpContextAccessor.HttpContext.Session.SetInt32("UserId", parsedUserId);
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
                
                List<WishListModel> wishlists = new();
                List<UserModel> users = new();
                List<ProductModel> products = new();

                var wishlistTask = _client.GetAsync($"WishList?userOnly=true");
                var userTask = _client.GetAsync("User");
                var productTask = _client.GetAsync("Product");

                await Task.WhenAll(wishlistTask, userTask, productTask);

                var wishlistResponse = await wishlistTask;
                var userResponse = await userTask;
                var productResponse = await productTask;

                if (userResponse.IsSuccessStatusCode)
                {
                    var userData = await userResponse.Content.ReadAsStringAsync();
                    users = JsonConvert.DeserializeObject<List<UserModel>>(userData)!;
                }

                if (productResponse.IsSuccessStatusCode)
                {
                    var productData = await productResponse.Content.ReadAsStringAsync();
                    products = JsonConvert.DeserializeObject<List<ProductModel>>(productData)!;
                }

                if (wishlistResponse.IsSuccessStatusCode)
                {
                    var wishlistData = await wishlistResponse.Content.ReadAsStringAsync();
                    wishlists = JsonConvert.DeserializeObject<List<WishListModel>>(wishlistData)!;

                    // Get username from token
                    string currentUsername = GetUsernameFromToken();
                    
                    foreach (var item in wishlists)
                    {
                        // Use the username from token if it's the current user's wishlist item
                        if (item.UserId == currentUserId)
                        {
                            item.UserName = currentUsername;
                        }
                        else
                        {
                            item.UserName = users.FirstOrDefault(u => u.UserId == item.UserId)?.UserName ?? "Unknown User";
                        }
                        
                        // Set ProductName from products list or from included Product navigation property
                        if (item.Product != null && !string.IsNullOrEmpty(item.Product.ProductName))
                        {
                            item.ProductName = item.Product.ProductName;
                        }
                        else
                        {
                            var product = products?.FirstOrDefault(p => p.ProductId == item.ProductId);
                            item.ProductName = product?.ProductName ?? "Unknown Product";
                        }
                    }
                    
                    // Group by ProductId and count duplicates
                    var groupedWishlists = wishlists
                        .GroupBy(w => w.ProductId)
                        .Select(g => {
                            var firstItem = g.First();
                            firstItem.Count = g.Count();
                            return firstItem;
                        })
                        .ToList();
                    
                    return View(groupedWishlists);
                }

                TempData["Error"] = "Failed to load wishlist data.";
                return View(new List<WishListModel>());
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error loading data: " + ex.Message;
                return View(new List<WishListModel>());
            }
        }

        // AddEdit methods have been removed as per requirements
        // Only Delete functionality is maintained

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
                    // Check if we have a JWT token but no user ID
                    var token = _httpContextAccessor.HttpContext?.Session.GetString("JWToken");
                    if (!string.IsNullOrEmpty(token))
                    {
                        // We have a token but no user ID - try to extract user info from token
                        var handler = new JwtSecurityTokenHandler();
                        var jwt = handler.ReadJwtToken(token);
                        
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

                // Get the wishlist item to check ownership
                var response = await _client.GetAsync($"WishList/{id}");
                if (response.IsSuccessStatusCode)
                {
                    var wishlistData = await response.Content.ReadAsStringAsync();
                    var wishlist = JsonConvert.DeserializeObject<WishListModel>(wishlistData);

                    // Check if the current user owns this wishlist item or is an admin/shopkeeper
                    string userRole = _httpContextAccessor.HttpContext?.Session.GetString("UserRole") ?? "";
                    bool isAdmin = userRole.Equals("Admin", StringComparison.OrdinalIgnoreCase);
                    bool isShopkeeper = userRole.Equals("Shopkeeper", StringComparison.OrdinalIgnoreCase);

                    if (wishlist != null && (wishlist.UserId == currentUserId || isAdmin || isShopkeeper))
                    {
                        // User owns this wishlist item or is an admin/shopkeeper, proceed with deletion
                        var deleteResponse = await _client.DeleteAsync($"WishList/{id}");
                        if (deleteResponse.IsSuccessStatusCode)
                        {
                            TempData["Success"] = "Wishlist item deleted successfully.";
                        }
                        else
                        {
                            TempData["Error"] = "Failed to delete wishlist item: " + await deleteResponse.Content.ReadAsStringAsync();
                        }
                    }
                    else
                    {
                        // User doesn't own this wishlist item and is not an admin/shopkeeper
                        TempData["Error"] = "You don't have permission to delete this wishlist item.";
                    }
                }
                else
                {
                    TempData["Error"] = "Wishlist item not found: " + await response.Content.ReadAsStringAsync();
                }
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"An error occurred: {ex.Message}";
            }

            return RedirectToAction(nameof(Index));
        }
        [HttpGet]
        public async Task<IActionResult> AddFromCart(int id)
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
                
                // Fetch cart item and convert it to wishlist
                var response = await _client.GetAsync($"Cart/{id}");
                if (!response.IsSuccessStatusCode)
                {
                    TempData["Error"] = "Failed to fetch cart item.";
                    return RedirectToAction("Index", "Cart");
                }

                var cartItem = JsonConvert.DeserializeObject<CartModel>(await response.Content.ReadAsStringAsync());

                if (cartItem == null)
                {
                    return RedirectToAction("Index", "Home");
                }
                
                // Ensure we're only adding our own cart items to wishlist
                if (cartItem.UserId != currentUserId)
                {
                    TempData["Error"] = "You can only add your own cart items to wishlist";
                    return RedirectToAction("Index", "Cart");
                }

                // Check if this product already exists in the user's wishlist
                var existingItemsResponse = await _client.GetAsync("WishList");
                HttpResponseMessage postResponse;
                
                if (existingItemsResponse.IsSuccessStatusCode)
                {
                    var existingItemsJson = await existingItemsResponse.Content.ReadAsStringAsync();
                    var existingItems = JsonConvert.DeserializeObject<List<WishListModel>>(existingItemsJson);
                    
                    // Filter to find items belonging to current user with the same product
                    var duplicateItem = existingItems?.FirstOrDefault(w => 
                        w.UserId == currentUserId && 
                        w.ProductId == cartItem.ProductId);
                    
                    if (duplicateItem != null)
                    {
                        // Update the existing item instead of creating a new one
                        duplicateItem.Count += 1;
                        
                        var updateJson = JsonConvert.SerializeObject(duplicateItem);
                        var updateContent = new StringContent(updateJson, Encoding.UTF8, "application/json");
                        
                        var updateResponse = await _client.PutAsync($"WishList/{duplicateItem.WishListId}", updateContent);
                        if (updateResponse.IsSuccessStatusCode)
                        {
                            TempData["Success"] = "Item already in wishlist. Count incremented.";
                            return RedirectToAction("Index");
                        }
                    }
                }
                
                // If no duplicate found or update failed, create new wishlist item
                var wishlistItem = new WishListModel
                {
                    UserId = currentUserId, // Use the current user ID from session
                    ProductId = cartItem.ProductId,
                    WishListItemName = cartItem.CartItemName ?? $"Wishlist Item {DateTime.Now.ToString("yyyyMMddHHmmss")}",
                    ProductName = cartItem.ProductName,
                    CreatedAt = DateTime.Now,
                    Count = 1
                };

                var json = JsonConvert.SerializeObject(wishlistItem);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                postResponse = await _client.PostAsync("WishList", content);
                 if (postResponse.IsSuccessStatusCode)
                {
                    TempData["Success"] = "Item moved to Wishlist successfully.";
                    return RedirectToAction("Index", "WishList");
                }

                TempData["Error"] = "Failed to move item to Wishlist.";
                return RedirectToAction("Index", "Cart");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error moving item to wishlist: " + ex.Message;
                return RedirectToAction("Index", "Cart");
            }
        }

        [HttpGet]
        public async Task<IActionResult> MoveToWishList(int productId)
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
                
                // Fetch product details
                var productResponse = await _client.GetAsync($"Product/{productId}");
                if (!productResponse.IsSuccessStatusCode)
                {
                    TempData["Error"] = "Failed to fetch product details.";
                    return RedirectToAction("Index", "Product");
                }

                var product = JsonConvert.DeserializeObject<ProductModel>(await productResponse.Content.ReadAsStringAsync());

                if (product == null)
                {
                    TempData["Error"] = "Product not found.";
                    return RedirectToAction("Index", "Product");
                }
                
                // Check if this product already exists in the user's wishlist
                var existingItemsResponse = await _client.GetAsync("WishList");
                HttpResponseMessage postResponse;
                
                if (existingItemsResponse.IsSuccessStatusCode)
                {
                    var existingItemsJson = await existingItemsResponse.Content.ReadAsStringAsync();
                    var existingItems = JsonConvert.DeserializeObject<List<WishListModel>>(existingItemsJson);
                    
                    // Filter to find items belonging to current user with the same product
                    var duplicateItem = existingItems?.FirstOrDefault(w => 
                        w.UserId == currentUserId && 
                        w.ProductId == productId);
                    
                    if (duplicateItem != null)
                    {
                        // Update the existing item instead of creating a new one
                        duplicateItem.Count += 1;
                        
                        var updateJson = JsonConvert.SerializeObject(duplicateItem);
                        var updateContent = new StringContent(updateJson, Encoding.UTF8, "application/json");
                        
                        var updateResponse = await _client.PutAsync($"WishList/{duplicateItem.WishListId}", updateContent);
                        if (updateResponse.IsSuccessStatusCode)
                        {
                            TempData["Success"] = "Item already in wishlist. Count incremented.";
                            return RedirectToAction("Index");
                        }
                    }
                }
                
                // If no duplicate found or update failed, create new wishlist item
                var wishlistItem = new WishListModel
                {
                    UserId = currentUserId,
                    ProductId = productId,
                    WishListItemName = $"Wishlist Item {DateTime.Now.ToString("yyyyMMddHHmmss")}",
                    ProductName = product.ProductName,
                    CreatedAt = DateTime.Now,
                    Count = 1
                };
                
                var json = JsonConvert.SerializeObject(wishlistItem);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                postResponse = await _client.PostAsync("WishList", content);
                if (postResponse.IsSuccessStatusCode)
                {
                    TempData["Success"] = "Item added to Wishlist successfully.";
                    return RedirectToAction("Index", "WishList");
                }

                TempData["Error"] = "Failed to add item to Wishlist.";
                return RedirectToAction("Index", "Product");
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Error adding item to wishlist: " + ex.Message;
                return RedirectToAction("Index", "Product");
            }
        }

        private int ExtractUserIdFromToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return 0;

            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(token);

            var userIdClaim = jwt.Claims.FirstOrDefault(c =>
                (c != null && c.Type.Equals("userId", StringComparison.OrdinalIgnoreCase)) ||
                (c != null && c.Type == "sub") ||
                (c != null && c.Type == "id") ||
                (c != null && c.Type == "nameid") ||
                (c != null && c.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier"));

            if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int parsedUserId))
            {
                return parsedUserId;
            }

            return 0;
        }
    }
}
