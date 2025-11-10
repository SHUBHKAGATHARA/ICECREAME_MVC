namespace IceCreame_MVC.Models
{
    public class DashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int TotalProducts { get; set; }
        public int TotalOrders { get; set; }
        public decimal? TotalRevenue { get; set; }
        
        // Data for charts
        public List<MonthlyData> MonthlySales { get; set; } = new List<MonthlyData>();
        public List<CategoryData> ProductsByCategory { get; set; } = new List<CategoryData>();
        public List<UserActivityData> UserActivity { get; set; } = new List<UserActivityData>();
        public List<UserRevenueData> UserRevenueOrderCount { get; set; } = new List<UserRevenueData>();
    }
    
    public class MonthlyData
    {
        public string Month { get; set; } = string.Empty;
        public decimal Sales { get; set; }
        public int OrderCount { get; set; }
    }
    
    public class CategoryData
    {
        public string CategoryName { get; set; } = string.Empty;
        public int ProductCount { get; set; }
    }
    
    public class UserActivityData
    {
        public string Day { get; set; } = string.Empty;
        public int NewUsers { get; set; }
        public int ActiveUsers { get; set; }
    }
    
    public class UserRevenueData
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public int OrderCount { get; set; }
        public decimal TotalRevenue { get; set; }
    }
}
