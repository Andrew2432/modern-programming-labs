using CinemaBooking.Domain.Models;

namespace CinemaBooking.Api.Data;

// Клас збереження: прості властивості для таблиці.
// Доменні сутності (Screening, Ticket) для EF Core не змінюємо.
public sealed class ScreeningRow
{
    public Guid Id { get; set; }
    public string MovieTitle { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string HallName { get; set; } = "";
    public int TotalSeats { get; set; }
    public DateTime StartTime { get; set; }
    public ScreeningStatus Status { get; set; }

    // Один сеанс має багато квитків (one-to-many).
    public List<TicketRow> Tickets { get; set; } = [];
}
