using Microsoft.AspNetCore.Http;

namespace IceCreame_MVC.Helpers
{
    public static class ViewHelper
    {
        public static bool IsAdminOrShopkeeper(IHttpContextAccessor httpContextAccessor)
        {
            var role = httpContextAccessor.HttpContext?.Session.GetString("UserRole");
            return role == "Admin" || role == "Shopkeeper";
        }
        
        public static bool IsCustomer(IHttpContextAccessor httpContextAccessor)
        {
            var role = httpContextAccessor.HttpContext?.Session.GetString("UserRole");
            return role == "Customer";
        }
        
        public static string GetUserRole(IHttpContextAccessor httpContextAccessor)
        {
            return httpContextAccessor.HttpContext?.Session.GetString("UserRole") ?? "";
        }
        
        public static bool IsAuthenticated(IHttpContextAccessor httpContextAccessor)
        {
            return !string.IsNullOrEmpty(httpContextAccessor.HttpContext?.Session.GetString("UserRole"));
        }
    }
}
