namespace CinemaBooking.Api;

// Тіло POST /screenings.
public sealed record CreateScreeningRequest(
    string MovieTitle,
    int DurationMinutes,
    string HallName,
    int TotalSeats);

// Тіло POST /screenings/{id}/reservations.
public sealed record ReserveSeatRequest(
    int Row,
    int Number,
    decimal Price);

// Квиток у відповіді API.
public sealed record TicketResponse(
    int Row,
    int Number,
    decimal Price);

// Відповідь API: не віддаємо клієнту ні доменні сутності, ні класи збереження.
public sealed record ScreeningResponse(
    Guid Id,
    string MovieTitle,
    string HallName,
    DateTime StartsAt,
    string Status,
    int AvailableSeats,
    List<TicketResponse> Tickets);
