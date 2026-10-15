using LeadDiscovery.Domain.Products;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LeadDiscovery.Infrastructure.Persistence.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Products");
        builder.HasKey(product => product.Id);
        builder.HasAlternateKey(product => new { product.Id, product.OwnerUserId });
        builder.HasIndex(product => product.OwnerUserId);
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(product => product.OwnerUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(product => product.Name).HasMaxLength(200).IsRequired();
        builder.Property(product => product.Description).HasMaxLength(4000).IsRequired();
        builder.Property(product => product.SolvedProblem).HasMaxLength(2000);
        builder.Property(product => product.Country).HasMaxLength(2);
        builder.Property(product => product.Region).HasMaxLength(100);
        builder.Property(product => product.Currency).HasMaxLength(3);
        builder.Property(product => product.SalesModel).HasConversion<string>().HasMaxLength(10);
        builder.Property(product => product.TargetIndustries).HasColumnType("text[]");
        builder.Property(product => product.Notes).HasMaxLength(4000);
        builder.Property(product => product.MinPrice).HasPrecision(18, 2);
        builder.Property(product => product.MaxPrice).HasPrecision(18, 2);
    }
}
