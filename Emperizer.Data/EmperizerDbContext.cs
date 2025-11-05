using Microsoft.EntityFrameworkCore;
using Models = Emperizer.Data.Models;

namespace Emperizer.Data
{
    public class EmperizerDbContext : DbContext
    {
        public EmperizerDbContext(DbContextOptions<EmperizerDbContext> options) : base(options) { }

        // DbSets
        public DbSet<Models.Alert> Alerts => Set<Models.Alert>();
        public DbSet<Models.ConfigGlobal> ConfigGlobals => Set<Models.ConfigGlobal>();
        public DbSet<Models.Instrument> Instruments => Set<Models.Instrument>();
        public DbSet<Models.ConfigOverride> ConfigOverrides => Set<Models.ConfigOverride>();
        public DbSet<Models.ConfigAudit> ConfigAudits => Set<Models.ConfigAudit>();
        public DbSet<Models.UIState> UIStates => Set<Models.UIState>();

        protected override void OnModelCreating(ModelBuilder b)
        {
            base.OnModelCreating(b);

            // --- ConfigGlobal ---
            b.Entity<Models.ConfigGlobal>(e =>
            {
                e.HasKey(x => x.Id);
            });

            // --- Instruments ---
            b.Entity<Models.Instrument>(e =>
            {
                e.HasKey(x => x.Id);
                e.HasIndex(x => x.InternalSymbol).IsUnique();
                e.Property(x => x.InternalSymbol).IsRequired();
                e.Property(x => x.BrokerSymbol).IsRequired();

                e.Property(x => x.Active).HasDefaultValue(true);
                e.Property(x => x.PriceDecimals).HasDefaultValue(5);
                e.Property(x => x.PipSize).HasMaxLength(32);
                e.Property(x => x.TickSize).HasMaxLength(32);
                e.Property(x => x.LotStep).HasDefaultValue(1);
                e.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            });

            // --- Alerts ---
            b.Entity<Models.Alert>(e =>
            {
                e.HasKey(x => x.Id);

                e.Property(x => x.Symbol).IsRequired().HasMaxLength(32)
                    .UseCollation("NOCASE"); // case-insensitive comparisons in SQLite

                e.Property(x => x.Direction).IsRequired().HasMaxLength(8); // "Buy"/"Sell"

                e.Property(x => x.State).IsRequired().HasMaxLength(32).HasDefaultValue("New");

                e.Property(x => x.AlertPrice).HasPrecision(18, 8).IsRequired();
                e.Property(x => x.TargetPrice).HasPrecision(18, 8).IsRequired();
                e.Property(x => x.PhantomStop).HasPrecision(18, 8).IsRequired();

                // --- new exit fields ---
                e.Property(x => x.ExitPrice).HasPrecision(18, 8);   // nullable
                e.Property(x => x.ExitReason).HasMaxLength(16);     // nullable
                e.Property(x => x.ExitedAt);                        // nullable

                e.Property(x => x.CreatedAt).IsRequired()
                    .HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasIndex(x => x.Symbol).IsUnique();
                e.HasIndex(x => x.State);
                e.HasIndex(x => x.UpdatedAt);

            });


            // --- ConfigOverrides ---
            b.Entity<Models.ConfigOverride>(e =>
            {
                e.ToTable("ConfigOverrides");
                e.HasKey(x => x.Id);

                e.HasOne(x => x.Instrument)
                    .WithMany()
                    .HasForeignKey(x => x.InstrumentId)
                    .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(x => x.InstrumentId).IsUnique();

                e.Property(x => x.AllocationPct).HasPrecision(18, 8);
                e.Property(x => x.MaxOpenRisk).HasPrecision(18, 8);
                e.Property(x => x.BufferPips).HasPrecision(18, 8);
                e.Property(x => x.Trail1Pct).HasPrecision(18, 8);
                e.Property(x => x.Trail2Pct).HasPrecision(18, 8);

                e.Property(x => x.Enabled).HasDefaultValue(true);
                e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            });

            // --- ConfigAudits ---
            b.Entity<Models.ConfigAudit>(e =>
            {
                e.ToTable("ConfigAudits");
                e.HasKey(x => x.Id);

                e.Property(x => x.Scope).IsRequired().HasMaxLength(32);
                e.Property(x => x.Field).IsRequired().HasMaxLength(64);
                e.Property(x => x.OldValue).HasMaxLength(256);
                e.Property(x => x.NewValue).HasMaxLength(256);
                e.Property(x => x.Reason).HasMaxLength(256);
                e.Property(x => x.ChangedBy).HasMaxLength(64);
                e.Property(x => x.CorrelationId).HasMaxLength(64);
                e.Property(x => x.ConfigVersion).HasMaxLength(32);
                e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");

                e.HasIndex(x => new { x.Scope, x.InstrumentId, x.Field, x.CreatedAt });
            });

            // --- UIState ---
            b.Entity<Models.UIState>(e =>
            {
                e.ToTable("UIStates");
                e.HasKey(x => x.Id);

                e.Property(x => x.Key).IsRequired().HasMaxLength(64)
                    .UseCollation("NOCASE"); // case-insensitive keys
                e.Property(x => x.ValueJson).HasMaxLength(2048);
                e.Property(x => x.UserId).HasMaxLength(64);
                e.Property(x => x.Notes).HasMaxLength(256);

                e.HasIndex(x => new { x.UserId, x.Key }).IsUnique();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
            });
        }
    }
}
