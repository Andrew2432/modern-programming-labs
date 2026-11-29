namespace CinemaBooking.Api;

public sealed record ScreeningResponse(
    Guid Id,
    string MovieTitle,
    string HallName,
    DateTime StartsAt,
    string Status,
    int AvailableSeats);

public sealed record CreateScreeningRequest(
    string MovieTitle,
    int DurationMinutes,
    string HallName,
    int TotalSeats);

public sealed record ReserveSeatRequest(
    int Row,
    int Number,
    decimal Price);
