using CinemaBooking.Api;
using CinemaBooking.App.Services;
using CinemaBooking.Domain;
using CinemaBooking.Domain.Extensions;
using CinemaBooking.Domain.Models;
using CinemaBooking.Domain.Repositories;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(new InMemoryRepository<Screening>());
builder.Services.AddSingleton(new BookingService(new InMemoryRepository<Ticket>(), _ => { }));
builder.Services.AddSingleton<IReceiptSender, ConsoleReceiptSender>();
builder.Services.AddTransient<TicketApplicationService>();

var app = builder.Build();

var sync = new object();

app.MapGet("/screenings", (InMemoryRepository<Screening> screenings) =>
{
    lock (sync)
    {
        return Results.Ok(screenings.GetAll().Select(ToResponse).ToList());
    }
});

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

app.MapPost("/screenings", (CreateScreeningRequest request, InMemoryRepository<Screening> screenings) =>
{
    if (string.IsNullOrWhiteSpace(request.MovieTitle) || request.DurationMinutes <= 0)
        return Results.BadRequest(new { error = "Назва фільму не може бути порожньою, тривалість має бути більшою за нуль." });

    try
    {
        var screening = new Screening
        {
            Movie = new Movie { Title = request.MovieTitle, DurationMinutes = request.DurationMinutes },
            Hall = new Hall(request.HallName, request.TotalSeats), 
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

app.MapPost("/screenings/{id:guid}/reservations",
    (Guid id, ReserveSeatRequest request, InMemoryRepository<Screening> screenings, TicketApplicationService service) =>
{
    lock (sync)
    {
        var screening = screenings.GetAll().FirstOrDefault(s => s.Id == id);
        if (screening is null)
            return Results.NotFound(new { error = "Сеанс не знайдено." });

        service.BookSeat(screening, new Seat(request.Row, request.Number), request.Price);
        return Results.Ok(ToResponse(screening));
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
