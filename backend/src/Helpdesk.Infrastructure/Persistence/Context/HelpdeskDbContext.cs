using Helpdesk.Domain.Identity;
using Helpdesk.Domain.Tickets;
using Helpdesk.Infrastructure.Persistence.Converters;
using Helpdesk.Infrastructure.Persistence.Models;
using Helpdesk.Infrastructure.Persistence.Services;
using Microsoft.EntityFrameworkCore;

// The immutable migration designer and snapshot refer to HelpdeskDbContext in this namespace.
namespace Helpdesk.Infrastructure.Persistence;

public sealed class HelpdeskDbContext(DbContextOptions<HelpdeskDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketComment> Comments => Set<TicketComment>();
    public DbSet<TicketStatusTransition> StatusTransitions => Set<TicketStatusTransition>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcTicksConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDbFunction(() => SqliteTicketSearch.Contains(null!, null!))
            .HasName(SqliteTicketSearch.FunctionName);

        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("Users");
            entity.Property(user => user.Id).ValueGeneratedNever();
            entity.Property(user => user.Role).HasConversion<string>().HasDefaultValue(UserRole.Requester);
            entity.Property(user => user.IsEnabled).HasDefaultValue(true);
            entity.HasIndex(user => user.Email).IsUnique();
        });

        modelBuilder.Entity<Ticket>(entity =>
        {
            entity.ToTable("Tickets");
            entity.Property(ticket => ticket.Title).HasMaxLength(Ticket.MaxTitleLength);
            entity.Property(ticket => ticket.Description).HasMaxLength(Ticket.MaxDescriptionLength);
            entity.Property(ticket => ticket.Priority).HasConversion<string>();
            entity.Property(ticket => ticket.Status).HasConversion<string>();
            // Explicitly register the get-only properties used by the domain constructor.
            entity.Property(ticket => ticket.CreatedAt);
            entity.Property(ticket => ticket.CreatedBy);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(ticket => ticket.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(ticket => new { ticket.CreatedBy, ticket.CreatedAt, ticket.Id })
                .IsDescending(false, true, true);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(ticket => ticket.SupportUserId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(ticket => new { ticket.SupportUserId, ticket.CreatedAt, ticket.Id })
                .IsDescending(false, true, true);
        });

        modelBuilder.Entity<TicketComment>(entity =>
        {
            entity.ToTable("Comments");
            entity.Property(comment => comment.Text).HasMaxLength(CommentText.MaxLength);
            entity.Property(comment => comment.AuthorKind).HasConversion<string>().HasDefaultValue(UserRole.Requester);
            entity.HasOne<Ticket>().WithMany().HasForeignKey(comment => comment.TicketId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(comment => comment.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(comment => new { comment.TicketId, comment.CreatedAt, comment.Id });
        });

        modelBuilder.Entity<TicketStatusTransition>(entity =>
        {
            entity.ToTable("TicketStatusTransitions", table =>
                table.HasCheckConstraint("CK_TicketStatusTransitions_Sequence", "Sequence > 0"));
            entity.HasKey(step => new { step.TicketId, step.Sequence });
            entity.Property(step => step.FromStatus).HasConversion<string>();
            entity.Property(step => step.ToStatus).HasConversion<string>();
            entity.HasOne<Ticket>().WithMany().HasForeignKey(step => step.TicketId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<UserAccount>().WithMany().HasForeignKey(step => step.ChangedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
