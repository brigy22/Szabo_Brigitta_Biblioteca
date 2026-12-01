using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Models;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;

    public OrdersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Orders
    public async Task<IActionResult> Index(int? customerID)
    {
        var orders = _context.Order
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .AsQueryable();

        if (customerID.HasValue)
        {
            orders = orders.Where(o => o.CustomerID == customerID);
        }

        ViewData["CustomerID"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name),
            "CustomerID",
            "Name",
            customerID);

        ViewData["CurrentCustomer"] = customerID;

        return View(await orders
            .OrderByDescending(o => o.OrderDate)
            .ThenByDescending(o => o.OrderID)
            .ToListAsync());
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var order = await _context.Order
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(o => o.OrderID == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    // GET: Orders/Create
    public IActionResult Create()
    {
        LoadLists();

        return View(new Order
        {
            OrderDate = DateTime.Today
        });
    }

    // POST: Orders/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("CustomerID,BookID,OrderDate")] Order order)
    {
        ModelState.Remove("Customer");
        ModelState.Remove("Book");

        if (ModelState.IsValid)
        {
            _context.Add(order);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        LoadLists(order.CustomerID, order.BookID);

        return View(order);
    }

    // GET: Orders/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var order = await _context.Order.FindAsync(id);

        if (order == null)
        {
            return NotFound();
        }

        LoadLists(order.CustomerID, order.BookID);

        return View(order);
    }

    // POST: Orders/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("OrderID,CustomerID,BookID,OrderDate")] Order order)
    {
        if (id != order.OrderID)
        {
            return NotFound();
        }

        ModelState.Remove("Customer");
        ModelState.Remove("Book");

        if (!ModelState.IsValid)
        {
            LoadLists(order.CustomerID, order.BookID);

            return View(order);
        }

        var existingOrder = await _context.Order.FindAsync(id);

        if (existingOrder == null)
        {
            return NotFound();
        }

        existingOrder.CustomerID = order.CustomerID;
        existingOrder.BookID = order.BookID;
        existingOrder.OrderDate = order.OrderDate;

        await _context.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    // Dropdown-uri
    private void LoadLists(
        int? customerID = null,
        int? bookID = null)
    {
        ViewData["CustomerID"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name),
            "CustomerID",
            "Name",
            customerID);

        ViewData["BookID"] = new SelectList(
            _context.Book.OrderBy(b => b.Title),
            "ID",
            "Title",
            bookID);
    }

    // GET: Orders/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var order = await _context.Order
            .AsNoTracking()
            .Include(o => o.Customer)
            .Include(o => o.Book)
            .FirstOrDefaultAsync(o => o.OrderID == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    // POST: Orders/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var order = await _context.Order.FindAsync(id);

        if (order != null)
        {
            _context.Order.Remove(order);
            await _context.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }
}