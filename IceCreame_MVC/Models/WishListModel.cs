using System;
using System.ComponentModel.DataAnnotations;

namespace IceCreame_MVC.Models
{
    public class WishListModel
    {
        public int WishListId { get; set; }

        [Display(Name = "User ID")]
        public int? UserId { get; set; }

        [Required]
        [Display(Name = "Product ID")]
        public int? ProductId { get; set; }
        
        [Required]
        [Display(Name = "Wishlist Item Name")]
        public string? WishListItemName { get; set; }

        [Display(Name = "Price")]
        public decimal Price { get; set; }

        [Display(Name = "Created At")]
        public DateTime? CreatedAt { get; set; }
        
        [Display(Name = "Count")]
        public int Count { get; set; } = 1;

        // Navigation properties for display
        public string? UserName { get; set; }
        
        [Display(Name = "Product Name")]
        public string? ProductName { get; set; }
        
        // Navigation property for Product
        public ProductModel? Product { get; set; }
    }
}
