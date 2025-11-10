using System.ComponentModel.DataAnnotations;

namespace IceCreame_MVC.Models
{
    public class OrderItemModel
    {
        public int OrderItemId { get; set; }
        
        [Display(Name = "Order Item Name")]
        public string? OrderItemName { get; set; }
        
        [Required(ErrorMessage = "Order ID is required")]
        [Display(Name = "Order")]
        public int OrderId { get; set; }
        
        [Required(ErrorMessage = "Product ID is required")]
        [Display(Name = "Product")]
        public int ProductId { get; set; }
        
        [Required(ErrorMessage = "Quantity is required")]
        [Range(1, 100, ErrorMessage = "Quantity must be between 1 and 100")]
        public int Quantity { get; set; }
        
        [Required(ErrorMessage = "Unit Price is required")]
        [Display(Name = "Unit Price")]
        [DataType(DataType.Currency)]
        public decimal? UnitPrice { get; set; }
        
        [Display(Name = "Total Price")]
        [DataType(DataType.Currency)]
        public decimal? TotalPrice { get; set; }
        
        [Display(Name = "Product Name")]
        public string? ProductName { get; set; }
    }
}