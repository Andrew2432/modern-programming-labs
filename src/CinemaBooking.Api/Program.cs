using CinemaBooking.Api;
using CinemaBooking.Api.Data;
using CinemaBooking.App.Services;
using CinemaBooking.Domain;
using CinemaBooking.Domain.Extensions;
using CinemaBooking.Domain.Models;
using CinemaBooking.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Сховище в пам’яті та сервіси з лабораторної №10.
builder.Services.AddSingleton(new InMemoryRepository<Screening>());
builder.Services.AddSingleton(new BookingService(new InMemoryRepository<Ticket>(), _ => { }));
builder.Services.AddSingleton<IReceiptSender, ConsoleReceiptSender>();
builder.Services.AddTransient<TicketApplicationService>();

// SQLite через EF Core; рядок підключення лежить в appsettings.json.
builder.Services.AddDbContext<CinemaDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapOpenApi();

// Колекції в пам’яті не потокобезпечні, а запити приходять паралельно.
var sync = new object();

// GET /screenings: список сеансів; необов’язковий фільтр ?status=SalesOpen
app.MapGet("/screenings", (string? status, InMemoryRepository<Screening> screenings) =>
{
    ScreeningStatus filter = default;
    bool hasFilter = !string.IsNullOrEmpty(status);

    if (hasFilter && (!Enum.TryParse(status, ignoreCase: true, out filter) || !Enum.IsDefined(filter)))
        return Results.BadRequest(new { error = $"Невідомий статус: {status}." });

    lock (sync)
    {
        var result = screenings.GetAll()
            .Where(s => !hasFilter || s.Status == filter)
            .Select(ToResponse)
            .ToList();

        return Results.Ok(result);
    }
});

// GET /screenings/{id}: один сеанс
app.MapGet("/screenings/{id:guid}", (Guid id, InMemoryRepository<Screening> screenings) =>
{
    lock (sync)
    {
        var screening = screenings.GetAll().FirstOrDefault(s => s.Id == id);

        return screening is null
            ? Results.NotFound(new { error = "Сеанс не знайдено." })
            : Results.Ok(ToResponse(screening));
    }
});

// POST /screenings: створити сеанс
app.MapPost("/screenings", (CreateScreeningRequest request, InMemoryRepository<Screening> screenings) =>
{
    if (string.IsNullOrWhiteSpace(request.MovieTitle) || request.DurationMinutes <= 0)
        return Results.BadRequest(new { error = "Назва фільму не може бути порожньою, тривалість має бути більшою за нуль." });

    try
    {
        var screening = new Screening
        {
            Movie = new Movie { Title = request.MovieTitle, DurationMinutes = request.DurationMinutes },
            Hall = new Hall(request.HallName, request.TotalSeats),   // Hall сам перевіряє назву й кількість місць
            Status = ScreeningStatus.SalesOpen
        };

        lock (sync)
        {
            screenings.Add(screening);
        }

        return Results.Created($"/screenings/{screening.Id}", ToResponse(screening));
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.GetFriendlyMessage() });
    }
});

// POST /screenings/{id}/reservations: забронювати місце
app.MapPost("/screenings/{id:guid}/reservations",
    (Guid id, ReserveSeatRequest request, InMemoryRepository<Screening> screenings, TicketApplicationService service) =>
{
    lock (sync)
    {
        var screening = screenings.GetAll().FirstOrDefault(s => s.Id == id);
        if (screening is null)
            return Results.NotFound(new { error = "Сеанс не знайдено." });

        try
        {
            service.BookSeat(screening, new Seat(request.Row, request.Number), request.Price);
            return Results.Ok(ToResponse(screening));
        }
        catch (InvalidOperationException ex)   // зайняте місце (DomainRuleViolationException) або закритий продаж
        {
            return Results.Conflict(new { error = ex.GetFriendlyMessage() });
        }
        catch (ArgumentException ex)           // ряд/місце ≤ 0, ціна ≤ 0, місця немає в залі
        {
            return Results.BadRequest(new { error = ex.GetFriendlyMessage() });
        }
    }
});

app.Run();

static ScreeningResponse ToResponse(Screening screening) => new(
    screening.Id,
    screening.Movie.Title,
    screening.Hall.Name,
    screening.StartsAt,
    screening.Status.ToString(),
    screening.AvailableSeats);
