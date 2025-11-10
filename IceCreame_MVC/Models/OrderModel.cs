using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Http;

namespace IceCreame_MVC.Models
{
    public class OrderModel
    {
        public int OrderId { get; set; }

        [Required]
        [Display(Name = "Order Name")]
        public string OrderName { get; set; } = string.Empty;

        [Required]
        [Display(Name = "User ID")]
        public int UserId { get; set; }

        [Required]
        [Display(Name = "Order Date")]
        [DataType(DataType.Date)]
        public DateTime OrderDate { get; set; } = DateTime.Now;

        [Required]
        [Display(Name = "Total Amount")]
        [DataType(DataType.Currency)]
        public decimal? TotalAmount { get; set; }

        [Display(Name = "Status")]
        public string? Status { get; set; }

        public string? UserName { get; set; }

        public string? InvoicePath { get; set; }

        [NotMapped]
        public IFormFile? InvoiceFile { get; set; }
        
        [NotMapped]
        public List<IFormFile>? ProjectImages { get; set; }
        
        public List<OrderItemModel> OrderItems { get; set; } = new List<OrderItemModel>();
    }
}
