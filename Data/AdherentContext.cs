using Microsoft.EntityFrameworkCore;

using WcfBeneficiaryService.Models;

namespace WcfBeneficiaryService.Data
{
    public class AdherentDbContext : DbContext
    {
        public AdherentDbContext(DbContextOptions<AdherentDbContext> options) : base(options)
        {
        }
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    => optionsBuilder.UseSqlServer("Name=AdherentDB");
        public DbSet<Beneficiaires_ONCF_ALL> Beneficiaires_ONCF_ALL { get; set; }
    }
}