
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using DemoMVC.Models;
using DemoMVC.Data;
using DemoMVC.Extensions;
using DemoMVC.Services;
using DemoMVC.Models.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using System.Threading.Tasks;
using SQLitePCL;

namespace DemoMVC.Controllers
{

    [Authorize(Roles = IdentityRoles.Admin)]
    public class PersonController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaginationService _paginationService;
        private readonly ILogger<PersonController> _logger;

        public PersonController(
            ApplicationDbContext context,
            IPaginationService paginationService,
            ILogger<PersonController> logger)
        {
            _context = context;
            _paginationService = paginationService;
            _logger = logger;
        }

        // GET: Person
        public async Task<IActionResult> Index(
            string? searchString,
            int page = 1,
            int pageSize = 10)
        {
            var query = _context.Persons
                .AsNoTracking()
                .SearchBy(
                    searchString,
                    person => person.PersonID,
                    person => person.FullName,
                    person => person.Address)
                .OrderBy(person => person.PersonID);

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
            var query = _context.Persons
                .AsNoTracking()
                .SearchBy(
                    searchString,
                    person => person.PersonID,
                    person => person.FullName,
                    person => person.Address)
                .OrderBy(person => person.PersonID);

            var paged = await _paginationService.GetPagedDataAsync(
                query,
                page,
                pageSize,
                cancellationToken);

            return Ok(new AjaxPagedResponse<PersonResponse>(
                paged.Items.Select(person => new PersonResponse(
                    person.PersonID!,
                    person.FullName,
                    person.Address)).ToArray(),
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
            var person = await _context.Persons
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.PersonID == id, cancellationToken);

            return person == null
                ? NotFound(new { message = "Không tìm thấy người." })
                : Ok(new PersonResponse(
                    person.PersonID!,
                    person.FullName,
                    person.Address));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxCreate(
            [FromBody] CreatePersonRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            if (await _context.Persons.AnyAsync(
                    person => person.PersonID == request.PersonID,
                    cancellationToken))
            {
                return Conflict(new { message = "Mã người đã tồn tại." });
            }

            var person = new Person
            {
                PersonID = request.PersonID,
                FullName = request.FullName,
                Address = request.Address
            };

            _context.Persons.Add(person);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to create Person.");
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể lưu người.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new PersonResponse(
                person.PersonID!,
                person.FullName,
                person.Address));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxUpdate(
            string id,
            [FromBody] UpdatePersonRequest request,
            CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return ValidationProblem(ModelState);
            }

            var person = await _context.Persons
                .FirstOrDefaultAsync(p => p.PersonID == id, cancellationToken);
            if (person == null)
            {
                return NotFound(new { message = "Không tìm thấy người." });
            }

            person.FullName = request.FullName;
            person.Address = request.Address;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to update Person {PersonId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể cập nhật người.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new PersonResponse(
                person.PersonID!,
                person.FullName,
                person.Address));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AjaxDelete(
            string id,
            CancellationToken cancellationToken)
        {
            var person = await _context.Persons
                .FirstOrDefaultAsync(p => p.PersonID == id, cancellationToken);
            if (person == null)
            {
                return NotFound(new { message = "Không tìm thấy người." });
            }

            _context.Persons.Remove(person);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                _logger.LogError(exception, "Unable to delete Person {PersonId}.", id);
                return Problem(
                    statusCode: StatusCodes.Status500InternalServerError,
                    title: "Không thể xóa người.",
                    detail: "Đã xảy ra lỗi khi lưu dữ liệu.");
            }

            return Ok(new { message = "Đã xóa người." });
        }

        // GET: Person/Create
        public IActionResult Create()
        {
            // Gọi đúng file view Create.cshtml trong thư mục Shared
            return View();
        }

        // POST: Person/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("PersonID,FullName,Address")] Person person)
        {
            if (ModelState.IsValid)
            {
                _context.Add(person);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View();
        }

        // GET: Person/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            if (id == null || _context.Persons == null)
            {
                return NotFound();
            }

            var person = await _context.Persons.FindAsync(id);
            if (person == null)
            {
                return NotFound();
            }
            return View(person);
        }

        // POST: Person/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("PersonID,FullName,Address")] Person person)
        {
            if (id != person.PersonID)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(person);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!PersonExists(person.PersonID))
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
            return View(person);
        }

        // GET: Person/Delete/5
        public async Task<IActionResult> Delete(string id)
        {
            if (id == null || _context.Persons == null)
            {
                return NotFound();
            }

            var person = await _context.Persons
                .FirstOrDefaultAsync(m => m.PersonID == id);
            if (person == null)
            {
                return NotFound();
            }

            return View(person);
        }

        // POST: Person/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            if (_context.Persons == null)
            {
                return Problem("Entity set 'ApplicationDbContext.Person' is null.");
            }

            var person = await _context.Persons.FindAsync(id);
            if (person != null)
            {
                _context.Persons.Remove(person);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        private bool PersonExists(string id)
        {
            return (_context.Persons?.Any(e => e.PersonID == id)).GetValueOrDefault();
        }
    }
}