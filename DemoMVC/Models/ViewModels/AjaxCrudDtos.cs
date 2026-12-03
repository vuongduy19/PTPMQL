using System.ComponentModel.DataAnnotations;

namespace DemoMVC.Models.ViewModels;

public sealed record AjaxPagedResponse<T>(
    IReadOnlyList<T> Items,
    int TotalItems,
    int CurrentPage,
    int PageSize,
    int TotalPages);

public sealed record KhoaResponse(string MaKhoa, string TenKhoa);

public sealed record CreateKhoaRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mã khoa.")]
    [StringLength(2, ErrorMessage = "Mã khoa tối đa 2 ký tự.")]
    public string MaKhoa { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên khoa.")]
    [StringLength(100, ErrorMessage = "Tên khoa tối đa 100 ký tự.")]
    public string TenKhoa { get; init; } = string.Empty;
}

public sealed record UpdateKhoaRequest
{
    [Required(ErrorMessage = "Vui lòng nhập tên khoa.")]
    [StringLength(100, ErrorMessage = "Tên khoa tối đa 100 ký tự.")]
    public string TenKhoa { get; init; } = string.Empty;
}

public sealed record PersonResponse(
    string PersonID,
    string? FullName,
    string? Address);

public sealed record CreatePersonRequest
{
    [Required(ErrorMessage = "Vui lòng nhập mã người.")]
    public string PersonID { get; init; } = string.Empty;

    public string? FullName { get; init; }

    public string? Address { get; init; }
}

public sealed record UpdatePersonRequest
{
    public string? FullName { get; init; }

    public string? Address { get; init; }
}

public sealed record SanPhamResponse(
    int Id,
    string TenSanPham,
    decimal Gia,
    int SoLuong,
    string? MoTa);

public sealed record SaveSanPhamRequest
{
    [Required(ErrorMessage = "Tên sản phẩm không được để trống.")]
    [StringLength(100, ErrorMessage = "Tên sản phẩm tối đa 100 ký tự.")]
    public string TenSanPham { get; init; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập giá.")]
    [Range(0, 999999999, ErrorMessage = "Giá phải lớn hơn hoặc bằng 0.")]
    public decimal? Gia { get; init; }

    [Required(ErrorMessage = "Vui lòng nhập số lượng.")]
    [Range(0, 1000000, ErrorMessage = "Số lượng không hợp lệ.")]
    public int? SoLuong { get; init; }

    [StringLength(500, ErrorMessage = "Mô tả tối đa 500 ký tự.")]
    public string? MoTa { get; init; }
}

public sealed record SinhVienResponse(
    string MaSV,
    string HoTen,
    DateTime? NgaySinh,
    string MaKhoa,
    string? TenKhoa,
    int NamNhapHoc,
    string MaHeDaoTao,
    string MaNganh);

public sealed record CreateSinhVienRequest
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, ErrorMessage = "Họ tên tối đa 100 ký tự.")]
    public string HoTen { get; init; } = string.Empty;

    public DateTime? NgaySinh { get; init; }

    [Required(ErrorMessage = "Vui lòng chọn khoa.")]
    [StringLength(2)]
    public string MaKhoa { get; init; } = string.Empty;

    [Range(2000, 2100, ErrorMessage = "Năm nhập học phải từ 2000 đến 2100.")]
    public int NamNhapHoc { get; init; }

    [Required]
    [StringLength(2, MinimumLength = 2)]
    public string MaHeDaoTao { get; init; } = string.Empty;

    [Required]
    [StringLength(2, MinimumLength = 2)]
    public string MaNganh { get; init; } = string.Empty;
}

public sealed record UpdateSinhVienRequest
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(100, ErrorMessage = "Họ tên tối đa 100 ký tự.")]
    public string HoTen { get; init; } = string.Empty;

    public DateTime? NgaySinh { get; init; }

    [Required(ErrorMessage = "Vui lòng chọn khoa.")]
    [StringLength(2)]
    public string MaKhoa { get; init; } = string.Empty;
}
