using Microsoft.EntityFrameworkCore;

using WcfBeneficiaryService.Models;
using AdherentSyncApp.Models.Wafa;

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

        // Snapshots WAFA (API_Partenaires)
        public DbSet<AdherentWafaSnapshot> AdherentWafaSnapshots { get; set; }
        public DbSet<ConjointWafaSnapshot> ConjointWafaSnapshots { get; set; }
        public DbSet<EnfantWafaSnapshot> EnfantWafaSnapshots { get; set; }
    }
}
