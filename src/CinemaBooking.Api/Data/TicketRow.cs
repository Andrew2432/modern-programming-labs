namespace CinemaBooking.Api.Data;

public sealed class TicketRow
{
    public Guid Id { get; set; }
    public Guid ScreeningRowId { get; set; }   // зовнішній ключ на ScreeningRow
    public int SeatRow { get; set; }
    public int SeatNumber { get; set; }
    public decimal Price { get; set; }
}
