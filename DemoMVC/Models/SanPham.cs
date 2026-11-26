
using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models
{
    public class SanPham
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên sản phẩm không được để trống")]
        [StringLength(100)]
        public string TenSanPham { get; set; } = string.Empty;

        [Required(ErrorMessage = "Giá không được để trống")]
        [Range(0, 999999999, ErrorMessage = "Giá phải lớn hơn hoặc bằng 0")]
        public decimal Gia { get; set; }

        [Required(ErrorMessage = "Số lượng không được để trống")]
        [Range(0, 1000000, ErrorMessage = "Số lượng không hợp lệ")]
        public int SoLuong { get; set; }

        [StringLength(500)]
        public string? MoTa { get; set; }
    }
}
