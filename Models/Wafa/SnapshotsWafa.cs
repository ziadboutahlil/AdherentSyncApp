using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace AdherentSyncApp.Models.Wafa
{
    // Snapshots de l'état connu chez WAFA, dans la base API_Partenaires (même base que JobAdherents).
    // Ils sont mis à jour par le connecteur WAFA après chaque opération réussie, comme le fait ONCF.
    // Situation : 'A' = actif chez WAFA, 'D' = désactivé (radié).

    public interface ISnapshotWafa
    {
        string? Situation { get; set; }
    }

    [Table("ADHERENT_WAFA_SNAPSHOT")]
    public class AdherentWafaSnapshot : ISnapshotWafa
    {
        [Key]
        public string NUM_ADHERENT { get; set; } = "";
        public string? CNIE { get; set; }
        public string? NOM { get; set; }
        public string? PRENOM { get; set; }
        public DateTime? DATE_NAISSANCE { get; set; }
        public string? GENRE { get; set; }
        public string? GSM { get; set; }
        public string? SECTEUR { get; set; }
        public string? SITUATION_ADHERENT { get; set; }
        public DateTime? DATE_OUVERTURE_DROIT { get; set; }
        public string? RIB { get; set; }
        public string? EMAIL { get; set; }
        public string? Situation { get; set; }
    }

    [Table("CONJOINT_WAFA_SNAPSHOT")]
    public class ConjointWafaSnapshot : ISnapshotWafa
    {
        [Key]
        public string NUM_BENEFICIAIRE_CONJOINT { get; set; } = "";
        public string? NUM_ADHERENT { get; set; }
        public string? CNIE_CONJOINT { get; set; }
        public string? NOM { get; set; }
        public string? PRENOM { get; set; }
        public DateTime? DATE_NAISSANCE { get; set; }
        public string? GENRE { get; set; }
        public DateTime? DATE_OUVERTURE_DROIT { get; set; }
        public string? VEUF_VE { get; set; }
        public string? Type_Beneficiaire { get; set; }
        public string? RIB { get; set; }
        public string? EMAIL { get; set; }
        public string? Situation { get; set; }
    }

    [Table("ENFANT_WAFA_SNAPSHOT")]
    public class EnfantWafaSnapshot : ISnapshotWafa
    {
        [Key]
        public string NUM_BENEFICIAIRE_ENFANT { get; set; } = "";
        public string? NUM_ADHERENT { get; set; }
        public string? NUM_BENEFICIAIRE_CONJOINT { get; set; }
        public string? NOM { get; set; }
        public string? PRENOM { get; set; }
        public DateTime? DATE_NAISSANCE { get; set; }
        public string? GENRE { get; set; }
        public string? TYPE_ENFANT { get; set; }
        public DateTime? DATE_OUVERTURE_DROIT { get; set; }
        public string? typeBeneficiaire { get; set; }
        public DateTime? DATE_DEBUT_SCOLARITE { get; set; }
        public DateTime? DATE_FIN_SCOLARITE { get; set; }
        public string? Situation { get; set; }
    }
}
