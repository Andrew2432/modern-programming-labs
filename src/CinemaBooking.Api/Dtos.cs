namespace CinemaBooking.Api;

public sealed record ScreeningResponse(
    Guid Id,
    string MovieTitle,
    string HallName,
    DateTime StartsAt,
    string Status,
    int AvailableSeats);
