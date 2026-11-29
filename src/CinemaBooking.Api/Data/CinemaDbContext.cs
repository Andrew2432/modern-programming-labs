using Microsoft.EntityFrameworkCore;

namespace CinemaBooking.Api.Data;

public sealed class CinemaDbContext(DbContextOptions<CinemaDbContext> options) : DbContext(options)
{
    public DbSet<ScreeningRow> Screenings => Set<ScreeningRow>();
    public DbSet<TicketRow> Tickets => Set<TicketRow>();
}
