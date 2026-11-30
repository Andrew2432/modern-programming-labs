using CinemaBooking.Api;
using CinemaBooking.Api.Data;
using CinemaBooking.App.Services;
using CinemaBooking.Domain;
using CinemaBooking.Domain.Extensions;
using CinemaBooking.Domain.Models;
using CinemaBooking.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Сервіси з лабораторної №10 і база даних SQLite.
builder.Services.AddSingleton(new BookingService(new InMemoryRepository<Ticket>(), _ => { }));
builder.Services.AddSingleton<IReceiptSender, ConsoleReceiptSender>();
builder.Services.AddTransient<TicketApplicationService>();
builder.Services.AddDbContext<CinemaDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

// GET /screenings: список сеансів; необов’язковий фільтр ?status=SalesOpen
app.MapGet("/screenings", async (string? status, CinemaDbContext db, CancellationToken token) =>
{
    ScreeningStatus filter = default;
    bool hasFilter = !string.IsNullOrEmpty(status);

    if (hasFilter && (!Enum.TryParse(status, ignoreCase: true, out filter) || !Enum.IsDefined(filter)))
        return Results.BadRequest(new { error = $"Невідомий статус: {status}." });

    // Лише читаємо, тому AsNoTracking. Include підвантажує квитки сеансу.
    IQueryable<ScreeningRow> query = db.Screenings
        .AsNoTracking()
        .Include(s => s.Tickets);

    if (hasFilter)
        query = query.Where(s => s.Status == filter);   // фільтр виконується в SQL

    var rows = await query.ToListAsync(token);

    return Results.Ok(rows.Select(ToResponse).ToList());
});

// GET /screenings/{id}: один сеанс
app.MapGet("/screenings/{id:guid}", async (Guid id, CinemaDbContext db, CancellationToken token) =>
{
    var row = await db.Screenings
        .AsNoTracking()
        .Include(s => s.Tickets)
        .FirstOrDefaultAsync(s => s.Id == id, token);

    return row is null
        ? Results.NotFound(new { error = "Сеанс не знайдено." })
        : Results.Ok(ToResponse(row));
});

// POST /screenings: створити сеанс
app.MapPost("/screenings", async (CreateScreeningRequest request, CinemaDbContext db, CancellationToken token) =>
{
    if (string.IsNullOrWhiteSpace(request.MovieTitle) || request.DurationMinutes <= 0)
        return Results.BadRequest(new { error = "Назва фільму не може бути порожньою, тривалість має бути більшою за нуль." });

    try
    {
        var hall = new Hall(request.HallName, request.TotalSeats);   // Hall сам перевіряє назву й кількість місць

        var row = new ScreeningRow
        {
            Id = Guid.NewGuid(),
            MovieTitle = request.MovieTitle,
            DurationMinutes = request.DurationMinutes,
            HallName = hall.Name,
            TotalSeats = hall.TotalSeats,
            StartTime = DateTime.Now,
            Status = ScreeningStatus.SalesOpen
        };

        db.Screenings.Add(row);
        await db.SaveChangesAsync(token);

        return Results.Created($"/screenings/{row.Id}", ToResponse(row));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.GetFriendlyMessage() });
    }
});

// POST /screenings/{id}/reservations: забронювати місце
app.MapPost("/screenings/{id:guid}/reservations",
    async (Guid id, ReserveSeatRequest request, CinemaDbContext db, TicketApplicationService service, CancellationToken token) =>
{
    var row = await db.Screenings
        .Include(s => s.Tickets)
        .FirstOrDefaultAsync(s => s.Id == id, token);

    if (row is null)
        return Results.NotFound(new { error = "Сеанс не знайдено." });

    try
    {
        // Правила бронювання перевіряє домен на предметному об’єкті з уже зайнятими місцями.
        var screening = ToDomain(row);
        service.BookSeat(screening, new Seat(request.Row, request.Number), request.Price);

        // Якщо правила пройдено, зберігаємо новий квиток у базі.
        // Id не задаємо: EF Core сам згенерує його для нового запису.
        row.Tickets.Add(new TicketRow
        {
            SeatRow = request.Row,
            SeatNumber = request.Number,
            Price = request.Price
        });
        await db.SaveChangesAsync(token);

        return Results.Ok(ToResponse(row));
    }
    catch (InvalidOperationException ex)   // зайняте місце (DomainRuleViolationException) або закритий продаж
    {
        return Results.Conflict(new { error = ex.GetFriendlyMessage() });
    }
    catch (ArgumentException ex)           // ряд/місце ≤ 0, ціна ≤ 0, місця немає в залі
    {
        return Results.BadRequest(new { error = ex.GetFriendlyMessage() });
    }
});

// DELETE /screenings/{id}: видалити сеанс (квитки видаляє база: ON DELETE CASCADE)
app.MapDelete("/screenings/{id:guid}", async (Guid id, CinemaDbContext db, CancellationToken token) =>
{
    var row = await db.Screenings.FirstOrDefaultAsync(s => s.Id == id, token);
    if (row is null)
        return Results.NotFound(new { error = "Сеанс не знайдено." });

    db.Screenings.Remove(row);
    await db.SaveChangesAsync(token);

    return Results.NoContent();
});

app.Run();

// Клас збереження -> відповідь API.
static ScreeningResponse ToResponse(ScreeningRow row) => new(
    row.Id,
    row.MovieTitle,
    row.HallName,
    row.StartTime,
    row.Status.ToString(),
    row.TotalSeats - row.Tickets.Count,
    row.Tickets.Select(t => new TicketResponse(t.SeatRow, t.SeatNumber, t.Price)).ToList());

// Клас збереження -> предметний об’єкт (з уже проданими квитками).
static Screening ToDomain(ScreeningRow row)
{
    var screening = new Screening
    {
        Movie = new Movie { Title = row.MovieTitle, DurationMinutes = row.DurationMinutes },
        Hall = new Hall(row.HallName, row.TotalSeats),
        StartsAt = row.StartTime,
        Status = row.Status
    };

    foreach (var ticket in row.Tickets)
        screening.RegisterTicket(new Ticket(screening, new Seat(ticket.SeatRow, ticket.SeatNumber), ticket.Price));

    return screening;
}
