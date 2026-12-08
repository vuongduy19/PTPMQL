using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using DemoMVC.Data;
using DemoMVC.Extensions;
using DemoMVC.Models;
using DemoMVC.Models.ViewModels;
using DemoMVC.Services;

namespace DemoMVC.Controllers
{
    [Authorize(Roles = IdentityRoles.Admin)]
    public class KhoaController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaginationService _paginationService;
        private readonly ILogger<KhoaController> _logger;

        public KhoaController(
            ApplicationDbContext context,
            IPaginationService paginationService,
            ILogger<KhoaController> logger)
        {
            _context = context;
            _paginationService = paginationService;
            _logger = logger;
        }

        // GET: Khoa
        public async Task<IActionResult> Index(
            string? searchString,
            int page = 1,
            int pageSize = 10)
        {
            var query = _context.Khoas
                .AsNoTracking()
                .SearchBy(searchString, khoa => khoa.MaKhoa, khoa => khoa.TenKhoa)
                .OrderBy(khoa => khoa.MaKhoa);

            var result = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize);
            result.SearchTerm = searchString?.Trim() ?? string.Empty;

            return View(result);
        }

        [HttpGet]
        public async Task<IActionResult> AjaxList(
            string? searchString,
            int page = 1,
            int pageSize = 10,
            CancellationToken cancellationToken = default)
        {
            var query = _context.Khoas
                .AsNoTracking()
                .SearchBy(searchString, khoa => khoa.MaKhoa, khoa => khoa.TenKhoa)
                .OrderBy(khoa => khoa.MaKhoa);

            var paged = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize,
                cancellationToken);

            return Ok(new AjaxPagedResponse<KhoaResponse>(
                paged.Items.Select(khoa => new KhoaResponse(
                    khoa.MaKhoa,
                    khoa.TenKhoa)).ToArray(),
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
            var khoa = await _context.Khoas
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.MaKhoa == id, cancellationToken);

            return khoa == null
                ? NotFound(new { message = "Không tìm thấy khoa." })
                : Ok(new KhoaResponse(khoa.MaKhoa, khoa.TenKhoa));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxCreate(
            [FromBody] CreateKhoaRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            if (await _context.Khoas.AnyAsync(
                    k => k.MaKhoa == request.MaKhoa,
                    cancellationToken))
            {
                return Conflict(new { message = "Mã khoa đã tồn tại." });
            }

            var khoa = new Khoa
            {
                MaKhoa = request.MaKhoa,
                TenKhoa = request.TenKhoa
            };

            _context.Khoas.Add(khoa);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to create Khoa.");
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể lưu khoa.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new KhoaResponse(khoa.MaKhoa, khoa.TenKhoa));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxUpdate(
            string id,
            [FromBody] UpdateKhoaRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var khoa = await _context.Khoas
                .FirstOrDefaultAsync(k => k.MaKhoa == id, cancellationToken);
            if (khoa == null)
            {
                return NotFound(new { message = "Không tìm thấy khoa." });
            }

            khoa.TenKhoa = request.TenKhoa;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to update Khoa {KhoaId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể cập nhật khoa.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new KhoaResponse(khoa.MaKhoa, khoa.TenKhoa));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxDelete(
            string id,
            CancellationToken cancellationToken)
        {
            var khoa = await _context.Khoas
                .FirstOrDefaultAsync(k => k.MaKhoa == id, cancellationToken);
            if (khoa == null)
            {
                return NotFound(new { message = "Không tìm thấy khoa." });
            }

            if (await _context.SinhViens.AnyAsync(
                    sv => sv.MaKhoa == id,
                    cancellationToken))
            {
                return Conflict(new
                {
                    message = "Không thể xóa khoa đang có sinh viên."
                });
            }

            _context.Khoas.Remove(khoa);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to delete Khoa {KhoaId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể xóa khoa.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new { message = "Đã xóa khoa." });
        }

        // GET: Khoa/Details/5
        public async Task<IActionResult> Details(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var khoa = await _context.Khoas
                .FirstOrDefaultAsync(m => m.MaKhoa == id);
            if (khoa == null)
            {
                return NotFound();
            }

            return View(khoa);
        }

        // GET: Khoa/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Khoa/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("MaKhoa,TenKhoa")] Khoa khoa)
        {
            if (ModelState.IsValid)
            {
                _context.Add(khoa);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(khoa);
        }

        // GET: Khoa/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var khoa = await _context.Khoas.FindAsync(id);
            if (khoa == null)
            {
                return NotFound();
            }
            return View(khoa);
        }

        // POST: Khoa/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("MaKhoa,TenKhoa")] Khoa khoa)
        {
            if (id != khoa.MaKhoa)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(khoa);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!KhoaExists(khoa.MaKhoa))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(khoa);
        }

        // GET: Khoa/Delete/5
        public async Task<IActionResult> Delete(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var khoa = await _context.Khoas
                .FirstOrDefaultAsync(m => m.MaKhoa == id);
            if (khoa == null)
            {
                return NotFound();
            }

            return View(khoa);
        }

        // POST: Khoa/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var khoa = await _context.Khoas.FindAsync(id);
            if (khoa != null)
            {
                _context.Khoas.Remove(khoa);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool KhoaExists(string id)
        {
            return _context.Khoas.Any(e => e.MaKhoa == id);
        }
    }
}
