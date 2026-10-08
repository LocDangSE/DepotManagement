using CleanArchitecture.Domain.Entities.Containers;
using CleanArchitecture.Domain.Entities.Audits;
using CleanArchitecture.Domain.Entities.LineOperators;
using CleanArchitecture.Domain.Entities.Movements;
using CleanArchitecture.Domain.Entities.Orders;
using CleanArchitecture.Domain.Entities.Yard;
using CleanArchitecture.Domain.Entities.Users;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<LineOperator> LineOperators => Set<LineOperator>();
    public DbSet<Container> Containers => Set<Container>();
    public DbSet<ContainerStay> ContainerStays => Set<ContainerStay>();
    public DbSet<Block> Blocks => Set<Block>();
    public DbSet<YardSlot> YardSlots => Set<YardSlot>();
    public DbSet<DeliveryOrder> DeliveryOrders => Set<DeliveryOrder>();
    public DbSet<DeliveryOrderItem> DeliveryOrderItems => Set<DeliveryOrderItem>();
    public DbSet<User> Users => Set<User>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ContainerMovement> ContainerMovements => Set<ContainerMovement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
