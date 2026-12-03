
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Extensions;
using DemoMVC.Models;
using DemoMVC.Services;

namespace DemoMVC.Controllers
{
    public class SanPhamController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaginationService _paginationService;

        public SanPhamController(
            ApplicationDbContext context,
            IPaginationService paginationService)
        {
            _context = context;
            _paginationService = paginationService;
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
                .ToListAsync();

            return Json(data);
        }

        // CREATE: Thêm sản phẩm
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([FromBody] SanPham model)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    message = "Dữ liệu không hợp lệ"
                });
            }

            model.Id = 0;

            _context.SanPhams.Add(model);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Thêm sản phẩm thành công!"
            });
        }

        // UPDATE: Cập nhật sản phẩm
        [HttpPut]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(
            int id, [FromBody] SanPham model)
        {
            if (id != model.Id)
            {
                return BadRequest(new
                {
                    message = "Mã sản phẩm không hợp lệ"
                });
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(new
                {
                    message = "Dữ liệu không hợp lệ"
                });
            }

            var sanPham = await _context.SanPhams.FindAsync(id);

            if (sanPham == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy sản phẩm"
                });
            }

            sanPham.TenSanPham = model.TenSanPham;
            sanPham.Gia = model.Gia;
            sanPham.SoLuong = model.SoLuong;
            sanPham.MoTa = model.MoTa;

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Cập nhật sản phẩm thành công!"
            });
        }

        // DELETE: Xóa sản phẩm
        [HttpDelete]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var sanPham = await _context.SanPhams.FindAsync(id);

            if (sanPham == null)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy sản phẩm"
                });
            }

            _context.SanPhams.Remove(sanPham);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Xóa sản phẩm thành công!"
            });
        }
    }
}
