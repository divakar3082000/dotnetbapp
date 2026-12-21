using System.Globalization;
using System.Linq;
using dotnetapp.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace dotnetapp.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
        }

        public DbSet<Brownie> Brownies { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Feedback> Feedbacks { get; set; }
        public DbSet<User> Users { get; set; }

        // AI FAQ chatbot tables.
        public DbSet<FaqEntity> Faqs => Set<FaqEntity>();
        public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Configure OrderItem → Brownie relation
            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.Brownie)
                .WithMany()
                .HasForeignKey(oi => oi.BrownieId);

            // Configure Order → OrderItem relation
            modelBuilder.Entity<Order>()
                .HasMany(o => o.OrderItems)
                .WithOne()
                .HasForeignKey("OrderId");

            // FAQ ids come from faqs.json, so don't auto-generate them.
            modelBuilder.Entity<FaqEntity>()
                .Property(f => f.Id)
                .ValueGeneratedNever();

            // Store the embedding vector as a comma-separated string in a single
            // text column, reconstructing the float[] on read.
            var vectorComparer = new ValueComparer<float[]>(
                (a, b) => a != null && b != null && a.SequenceEqual(b),
                v => v == null ? 0 : v.Aggregate(0, (acc, f) => HashCode.Combine(acc, f.GetHashCode())),
                v => (float[])v.Clone());

            var embeddingProperty = modelBuilder.Entity<FaqEntity>()
                .Property(f => f.Embedding)
                .HasConversion(
                    v => string.Join(",", v.Select(f => f.ToString(CultureInfo.InvariantCulture))),
                    v => string.IsNullOrEmpty(v)
                        ? Array.Empty<float>()
                        : v.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => float.Parse(s, CultureInfo.InvariantCulture))
                            .ToArray());

            embeddingProperty.Metadata.SetValueComparer(vectorComparer);
            embeddingProperty.HasColumnType("nvarchar(max)");
        }
    }
}