
using System;
using System.Linq;
using System.Threading.Tasks;
using DemoMVC.Data;
using DemoMVC.Extensions;
using DemoMVC.Models;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Controllers
{
    [Authorize(Roles = IdentityRoles.Admin)]
    public class SinhVienController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly SinhVienCodeGenerator _codeGenerator;
        private readonly IPaginationService _paginationService;
        private readonly ILogger<SinhVienController> _logger;

        public SinhVienController(
            ApplicationDbContext context,
            SinhVienCodeGenerator codeGenerator,
            IPaginationService paginationService,
            ILogger<SinhVienController> logger)
        {
            _context = context;
            _codeGenerator = codeGenerator;
            _paginationService = paginationService;
            _logger = logger;
        }

        // GET: SinhVien
        public async Task<IActionResult> Index(
            string? searchString,
            int page = 1,
            int pageSize = 10)
        {
            var query = _context.SinhViens
                .Include(sv => sv.Khoa)
                .AsNoTracking()
                .SearchBy(
                    searchString,
                    sv => sv.MaSV,
                    sv => sv.HoTen,
                    sv => sv.MaKhoa,
                    sv => sv.Khoa!.TenKhoa)
                .OrderBy(sv => sv.MaSV);

            var result = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize);
            result.SearchTerm = searchString?.Trim() ?? string.Empty;

            ViewBag.KhoaOptions = await _context.Khoas
                .AsNoTracking()
                .OrderBy(khoa => khoa.TenKhoa)
                .ToListAsync();

            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> AjaxList(
            string? searchString,
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var query = _context.SinhViens
                .Include(sv => sv.Khoa)
                .AsNoTracking()
                .SearchBy(
                    searchString,
                    sv => sv.MaSV,
                    sv => sv.HoTen,
                    sv => sv.MaKhoa,
                    sv => sv.Khoa!.TenKhoa)
                .OrderBy(sv => sv.MaSV);

            var paged = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize,
                cancellationToken);

            return Ok(new AjaxPagedResponse<SinhVienResponse>(
                paged.Items.Select(ToResponse).ToArray(),
                paged.TotalItems,
                paged.CurrentPage,
                paged.PageSize,
                paged.TotalPages));
        }

        [HttpGet]
        public async Task<IActionResult> AjaxDetails(
            string id,
            CancellationToken cancellationToken)
        {
            var sinhVien = await _context.SinhViens
                .Include(sv => sv.Khoa)
                .AsNoTracking()
                .FirstOrDefaultAsync(sv => sv.MaSV == id, cancellationToken);

            return sinhVien == null
                ? NotFound(new { message = "Không tìm thấy sinh viên." })
                : Ok(ToResponse(sinhVien));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxCreate(
            [FromBody] CreateSinhVienRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            if (!await _context.Khoas.AnyAsync(
                    khoa => khoa.MaKhoa == request.MaKhoa,
                    cancellationToken))
            {
                ModelState.AddModelError(
                    nameof(request.MaKhoa),
                    "Vui lòng chọn khoa hợp lệ.");
                return ValidationProblem(ModelState);
            }

            try
            {
                var sinhVien = new SinhVien
                {
                    HoTen = request.HoTen,
                    NgaySinh = request.NgaySinh,
                    MaKhoa = request.MaKhoa,
                    NamNhapHoc = request.NamNhapHoc,
                    MaHeDaoTao = request.MaHeDaoTao,
                    MaNganh = request.MaNganh,
                    MaSV = await _codeGenerator.GenerateAsync(
                        request.NamNhapHoc,
                        request.MaHeDaoTao,
                        request.MaNganh)
                };

                _context.SinhViens.Add(sinhVien);
                await _context.SaveChangesAsync(cancellationToken);

                var saved = await _context.SinhViens
                    .Include(sv => sv.Khoa)
                    .AsNoTracking()
                    .FirstAsync(sv => sv.MaSV == sinhVien.MaSV, cancellationToken);

                return Ok(ToResponse(saved));
            }
            catch (ArgumentException exception)
            {
                ModelState.AddModelError(string.Empty, exception.Message);
                return ValidationProblem(ModelState);
            }
            catch (InvalidOperationException exception)
            {
                ModelState.AddModelError(string.Empty, exception.Message);
                return ValidationProblem(ModelState);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to create SinhVien.");
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể lưu sinh viên.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxUpdate(
            string id,
            [FromBody] UpdateSinhVienRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var sinhVien = await _context.SinhViens
                .FirstOrDefaultAsync(sv => sv.MaSV == id, cancellationToken);
            if (sinhVien == null)
            {
                return NotFound(new { message = "Không tìm thấy sinh viên." });
            }

            if (!await _context.Khoas.AnyAsync(
                    khoa => khoa.MaKhoa == request.MaKhoa,
                    cancellationToken))
            {
                ModelState.AddModelError(
                    nameof(request.MaKhoa),
                    "Vui lòng chọn khoa hợp lệ.");
                return ValidationProblem(ModelState);
            }

            sinhVien.HoTen = request.HoTen;
            sinhVien.NgaySinh = request.NgaySinh;
            sinhVien.MaKhoa = request.MaKhoa;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to update SinhVien {StudentId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể cập nhật sinh viên.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            var updated = await _context.SinhViens
                .Include(sv => sv.Khoa)
                .AsNoTracking()
                .FirstAsync(sv => sv.MaSV == id, cancellationToken);

            return Ok(ToResponse(updated));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxDelete(
            string id,
            CancellationToken cancellationToken)
        {
            var sinhVien = await _context.SinhViens
                .FirstOrDefaultAsync(sv => sv.MaSV == id, cancellationToken);
            if (sinhVien == null)
            {
                return NotFound(new { message = "Không tìm thấy sinh viên." });
            }

            _context.SinhViens.Remove(sinhVien);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to delete SinhVien {StudentId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể xóa sinh viên.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new { message = "Đã xóa sinh viên." });
        }

        // GET: SinhVien/Details/2821050001
        public async Task<IActionResult> Details(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var sinhVien = await _context.SinhViens
                .Include(sv => sv.Khoa)
                .AsNoTracking()
                .FirstOrDefaultAsync(sv => sv.MaSV == id);

            if (sinhVien == null)
                return NotFound();

            return View(sinhVien);
        }

        // GET: SinhVien/Create
        public async Task<IActionResult> Create()
        {
            await NapDanhSachKhoa();

            var sinhVien = new SinhVien
            {
                NamNhapHoc = 2028,
                MaHeDaoTao = "21",
                MaNganh = "05"
            };

            return View(sinhVien);
        }

        // POST: SinhVien/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("HoTen,NgaySinh,MaKhoa,NamNhapHoc,MaHeDaoTao,MaNganh")]
            SinhVien sinhVien)
        {
            // Không cho chọn khoa không tồn tại
            bool khoaTonTai = await _context.Khoas
                .AnyAsync(k => k.MaKhoa == sinhVien.MaKhoa);

            if (!khoaTonTai)
            {
                ModelState.AddModelError(
                    nameof(sinhVien.MaKhoa),
                    "Vui lòng chọn khoa hợp lệ.");
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // TỰ ĐỘNG SINH MÃ SINH VIÊN
                    sinhVien.MaSV = await _codeGenerator.GenerateAsync(
                        sinhVien.NamNhapHoc,
                        sinhVien.MaHeDaoTao,
                        sinhVien.MaNganh);

                    _context.SinhViens.Add(sinhVien);
                    await _context.SaveChangesAsync();

                    TempData["Success"] =
                        "Thêm sinh viên thành công! Mã sinh viên: "
                        + sinhVien.MaSV;

                    return RedirectToAction(nameof(Index));
                }
                catch (ArgumentException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
                catch (DbUpdateException)
                {
                    ModelState.AddModelError(
                        string.Empty,
                        "Không thể lưu sinh viên. Vui lòng thử lại.");
                }
            }

            await NapDanhSachKhoa(sinhVien.MaKhoa);
            return View(sinhVien);
        }

        // GET: SinhVien/Edit/2821050001
        public async Task<IActionResult> Edit(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var sinhVien = await _context.SinhViens.FindAsync(id);

            if (sinhVien == null)
                return NotFound();

            await NapDanhSachKhoa(sinhVien.MaKhoa);

            return View(sinhVien);
        }

        // POST: SinhVien/Edit/2821050001
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            [Bind("MaSV,HoTen,NgaySinh,MaKhoa")]
            SinhVien formSinhVien)
        {
            if (id != formSinhVien.MaSV)
                return NotFound();

            var sinhVien = await _context.SinhViens.FindAsync(id);

            if (sinhVien == null)
                return NotFound();

            bool khoaTonTai = await _context.Khoas
                .AnyAsync(k => k.MaKhoa == formSinhVien.MaKhoa);

            if (!khoaTonTai)
            {
                ModelState.AddModelError(
                    nameof(formSinhVien.MaKhoa),
                    "Vui lòng chọn khoa hợp lệ.");
            }

            if (ModelState.IsValid)
            {
                // Giữ nguyên mã sinh viên, chỉ cập nhật thông tin
                sinhVien.HoTen = formSinhVien.HoTen;
                sinhVien.NgaySinh = formSinhVien.NgaySinh;
                sinhVien.MaKhoa = formSinhVien.MaKhoa;

                await _context.SaveChangesAsync();

                TempData["Success"] = "Cập nhật sinh viên thành công.";

                return RedirectToAction(nameof(Index));
            }

            await NapDanhSachKhoa(formSinhVien.MaKhoa);
            return View(formSinhVien);
        }

        // GET: SinhVien/Delete/2821050001
        public async Task<IActionResult> Delete(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var sinhVien = await _context.SinhViens
                .Include(sv => sv.Khoa)
                .AsNoTracking()
                .FirstOrDefaultAsync(sv => sv.MaSV == id);

            if (sinhVien == null)
                return NotFound();

            return View(sinhVien);
        }

        // POST: SinhVien/Delete/2821050001
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var sinhVien = await _context.SinhViens.FindAsync(id);

            if (sinhVien != null)
            {
                _context.SinhViens.Remove(sinhVien);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Xóa sinh viên thành công.";
            }

            return RedirectToAction(nameof(Index));
        }

        // Nạp dropdown khoa cho các trang Create/Edit
        private async Task NapDanhSachKhoa(string? maKhoaDuocChon = null)
        {
            var danhSachKhoa = await _context.Khoas
                .AsNoTracking()
                .OrderBy(k => k.TenKhoa)
                .ToListAsync();

            ViewBag.MaKhoa = new SelectList(
                danhSachKhoa,
                "MaKhoa",
                "TenKhoa",
                maKhoaDuocChon);
        }

        private static SinhVienResponse ToResponse(SinhVien sinhVien) =>
            new(
                sinhVien.MaSV,
                sinhVien.HoTen,
                sinhVien.NgaySinh,
                sinhVien.MaKhoa,
                sinhVien.Khoa?.TenKhoa,
                sinhVien.NamNhapHoc,
                sinhVien.MaHeDaoTao,
                sinhVien.MaNganh);
    }
}
