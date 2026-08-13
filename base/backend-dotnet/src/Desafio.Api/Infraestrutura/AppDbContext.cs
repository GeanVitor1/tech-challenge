using Desafio.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Desafio.Api.Infraestrutura;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Plano> Planos => Set<Plano>();

    public DbSet<Beneficiario> Beneficiarios => Set<Beneficiario>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Plano>(entidade =>
        {
            entidade.HasKey(p => p.Id);
            entidade.Property(p => p.Nome).HasMaxLength(60).IsRequired();
            entidade.Property(p => p.CodigoRegistroAns).HasMaxLength(6).IsRequired();
            entidade.HasIndex(p => p.Nome).IsUnique();
            entidade.HasIndex(p => p.CodigoRegistroAns).IsUnique();
            entidade.HasQueryFilter(p => p.ExcluidoEm == null);
        });

        modelBuilder.Entity<Beneficiario>(entidade =>
        {
            entidade.HasKey(b => b.Id);
            entidade.Property(b => b.NomeCompleto).HasMaxLength(120).IsRequired();
            entidade.Property(b => b.Cpf).HasMaxLength(11).IsRequired();
            entidade.Property(b => b.Status).HasConversion<string>().HasMaxLength(10).IsRequired();

            // A garantia real de unicidade do CPF é este índice único: a consulta prévia do
            // serviço recusa o pedido antes do banco, mas é a constraint que cobre a corrida
            // entre duas requisições simultâneas com o mesmo CPF.
            entidade.HasIndex(b => b.Cpf).IsUnique();

            // Exclusão lógica: o registro permanece no banco (e o CPF continua ocupado), mas
            // sai de todas as consultas padrão.
            entidade.HasQueryFilter(b => b.ExcluidoEm == null);

            entidade.HasOne(b => b.Plano)
                .WithMany()
                .HasForeignKey(b => b.PlanoId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
