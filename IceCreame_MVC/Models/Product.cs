using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace IceCreame_MVC.Models
{
public class ProductModel
{
    public int ProductId { get; set; }

    [Required(ErrorMessage = "Product name is required")]
    public string? ProductName { get; set; }

    public string? Description { get; set; }

    [Range(0.01, double.MaxValue, ErrorMessage = "Price must be greater than 0")]
    public decimal? Price { get; set; }

    [Required(ErrorMessage = "Brand is required")]
    public int? BrandId { get; set; }

    [Required(ErrorMessage = "Category is required")]
    public int? CategoryId { get; set; }

    public string? ProductImage { get; set; }

    [Display(Name = "Product Image")]
    public IFormFile? ProductFile { get; set; }

    public string? BrandName { get; set; }
    public string? CategoryName { get; set; }

    // For dropdowns
    public List<SelectListItem>? BrandList { get; set; }
    public List<SelectListItem>? CategoryList { get; set; }
}
}
