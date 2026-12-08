
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Extensions;
using DemoMVC.Models;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;

namespace DemoMVC.Controllers
{
    [Authorize(Roles = IdentityRoles.Admin)]
    public class SanPhamController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaginationService _paginationService;
        private readonly ILogger<SanPhamController> _logger;

        public SanPhamController(
            ApplicationDbContext context,
            IPaginationService paginationService,
            ILogger<SanPhamController> logger)
        {
            _context = context;
            _paginationService = paginationService;
            _logger = logger;
        }

        // Hiển thị giao diện
        public async Task<IActionResult> Index(
            string? searchString,
            int page = 1,
            int pageSize = 10)
        {
            var query = _context.SanPhams
                .AsNoTracking()
                .SearchBy(
                    searchString,
                    sanPham => sanPham.TenSanPham,
                    sanPham => sanPham.MoTa,
                    sanPham => sanPham.Id.ToString())
                .OrderByDescending(sanPham => sanPham.Id);

            var result = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize);
            result.SearchTerm = searchString?.Trim() ?? string.Empty;

            return View(result);
        }

        // READ: Lấy danh sách sản phẩm
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var data = await _context.SanPhams
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .Select(x => new SanPhamResponse(
                    x.Id,
                    x.TenSanPham,
                    x.Gia,
                    x.SoLuong,
                    x.MoTa))
                .ToListAsync();

            return Json(data);
        }

        [HttpGet]
        public async Task<IActionResult> AjaxList(
            string? searchString,
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var query = _context.SanPhams
                .AsNoTracking()
                .SearchBy(
                    searchString,
                    sanPham => sanPham.TenSanPham,
                    sanPham => sanPham.MoTa,
                    sanPham => sanPham.Id.ToString())
                .OrderByDescending(sanPham => sanPham.Id);

            var paged = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize,
                cancellationToken);

            return Ok(new AjaxPagedResponse<SanPhamResponse>(
                paged.Items.Select(sanPham => new SanPhamResponse(
                    sanPham.Id,
                    sanPham.TenSanPham,
                    sanPham.Gia,
                    sanPham.SoLuong,
                    sanPham.MoTa)).ToArray(),
                paged.TotalItems,
                paged.CurrentPage,
                paged.PageSize,
                paged.TotalPages));
        }

        [HttpGet]
        public async Task<IActionResult> AjaxDetails(
            int id,
            CancellationToken cancellationToken)
        {
            var sanPham = await _context.SanPhams
                .AsNoTracking()
                .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

            return sanPham == null
                ? NotFound(new { message = "Không tìm thấy sản phẩm." })
                : Ok(new SanPhamResponse(
                    sanPham.Id,
                    sanPham.TenSanPham,
                    sanPham.Gia,
                    sanPham.SoLuong,
                    sanPham.MoTa));
        }

        // CREATE: Thêm sản phẩm
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [FromBody] SaveSanPhamRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var sanPham = new SanPham
            {
                TenSanPham = request.TenSanPham,
                Gia = request.Gia!.Value,
                SoLuong = request.SoLuong!.Value,
                MoTa = request.MoTa
            };

            _context.SanPhams.Add(sanPham);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to create SanPham.");
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể lưu sản phẩm.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new SanPhamResponse(
                sanPham.Id,
                sanPham.TenSanPham,
                sanPham.Gia,
                sanPham.SoLuong,
                sanPham.MoTa));
        }

        // UPDATE: Cập nhật sản phẩm
        [AcceptVerbs("POST", "PUT")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(
            int id,
            [FromBody] SaveSanPhamRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var sanPham = await _context.SanPhams
                .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

            if (sanPham == null)
            {
                return NotFound(new { message = "Không tìm thấy sản phẩm." });
            }

            sanPham.TenSanPham = request.TenSanPham;
            sanPham.Gia = request.Gia!.Value;
            sanPham.SoLuong = request.SoLuong!.Value;
            sanPham.MoTa = request.MoTa;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to update SanPham {ProductId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể cập nhật sản phẩm.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new SanPhamResponse(
                sanPham.Id,
                sanPham.TenSanPham,
                sanPham.Gia,
                sanPham.SoLuong,
                sanPham.MoTa));
        }

        // DELETE: Xóa sản phẩm
        [AcceptVerbs("POST", "DELETE")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(
            int id,
            CancellationToken cancellationToken)
        {
            var sanPham = await _context.SanPhams
                .FirstOrDefaultAsync(product => product.Id == id, cancellationToken);

            if (sanPham == null)
            {
                return NotFound(new { message = "Không tìm thấy sản phẩm." });
            }

            _context.SanPhams.Remove(sanPham);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to delete SanPham {ProductId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể xóa sản phẩm.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new { message = "Đã xóa sản phẩm." });
        }
    }
}
