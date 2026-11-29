using Microsoft.EntityFrameworkCore;
using Vehicles.Core;
using Vehicles.Core.Storage;

namespace Vehicles.Storage.Ef;

// DbContext for one save or one load (a unit of work). The schema comes from the migrations
// in Migrations/ and is the same one SqlWorldStorage (ADO.NET) reads and writes.
public sealed class WorldContext(DbContextOptions<WorldContext> options) : DbContext(options)
{
    public const string TypeColumn = "Type";
    public const string GroupIdColumn = "GroupId";
    public const string SortOrderColumn = "SortOrder";

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<GroupRow> Groups => Set<GroupRow>();
    public DbSet<WorldInfoRow> WorldInfo => Set<WorldInfoRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorldInfoRow>(b =>
        {
            // One row describes the saved snapshot. The first migration inserts it.
            b.ToTable("WorldInfo", t => t.HasCheckConstraint("CK_WorldInfo_Id", "[Id] = 1"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).ValueGeneratedNever();
            b.HasData(new WorldInfoRow
            {
                Id = WorldInfoRow.SingletonId, Version = WorldMapper.FormatVersion, HasSnapshot = false
            });
        });

        modelBuilder.Entity<GroupRow>(b =>
        {
            b.ToTable("Groups", t => t.HasCheckConstraint("CK_Groups_Id", "[Id] IN (N'cars', N'boats')"));
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasMaxLength(20);
            b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<Vehicle>(b =>
        {
            // Inheritance mapping: TPH (Table Per Hierarchy). Car, Boat and AmphibiousCar
            // differ in behaviour, not in data, so one Vehicles table has no empty columns
            // and needs no JOIN. The Type column (discriminator) tells EF which class to create.
            b.ToTable("Vehicles", t =>
            {
                t.HasCheckConstraint("CK_Vehicles_Odometer", "[Odometer] >= 0");
                t.HasCheckConstraint("CK_Vehicles_Type", "[Type] IN (N'Car', N'Boat', N'AmphibiousCar')");
            });
            b.UseTphMappingStrategy();
            b.HasDiscriminator<string>(TypeColumn)
                .HasValue<Car>(nameof(Car))
                .HasValue<Boat>(nameof(Boat))
                .HasValue<AmphibiousCar>(nameof(AmphibiousCar));
            b.Property<string>(TypeColumn).HasMaxLength(30);

            b.HasKey(v => v.Id);
            b.Property(v => v.Id).ValueGeneratedNever(); // the domain creates the Guid
            // Make and Model are get-only: EF passes them to the (make, model) constructor.
            b.Property(v => v.Make).HasMaxLength(VehicleName.MaxLength).IsRequired();
            b.Property(v => v.Model).HasMaxLength(VehicleName.MaxLength).IsRequired();
            b.Property(v => v.Odometer);
            b.Ignore(v => v.Name); // value object, built from Make + Model
            b.Ignore(v => v.Kind); // the same as the discriminator value

            // Garage membership and order are storage details, so they are shadow properties:
            // the table has the columns, the Vehicle class has no GroupId field.
            b.Property<string>(GroupIdColumn).HasMaxLength(20).IsRequired();
            b.Property<int>(SortOrderColumn);
            b.HasIndex(SortOrderColumn).IsUnique();
            b.HasOne<GroupRow>().WithMany()
                .HasForeignKey(GroupIdColumn)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
