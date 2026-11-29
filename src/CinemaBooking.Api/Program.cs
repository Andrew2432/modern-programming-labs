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

app.Run();

static ScreeningResponse ToResponse(Screening screening) => new(
    screening.Id,
    screening.Movie.Title,
    screening.Hall.Name,
    screening.StartsAt,
    screening.Status.ToString(),
    screening.AvailableSeats);
