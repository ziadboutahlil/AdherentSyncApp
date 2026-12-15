using System.Globalization;
using AdherentSyncApp.Models.Wafa;

namespace AdherentSyncApp.Services.Wafa
{
    /// <summary>
    /// Convertit les corps WAFA envoyés (DTO) en entités de snapshot, comme PayloadConverter le fait pour ONCF.
    /// Chaque méthode fixe la Situation : ajout / modification = 'A', radiation = 'D', reconduction = 'A'.
    /// Les champs null d'une modification ne sont pas copiés sur la ligne existante.
    /// </summary>
    public static class WafaSnapshotConverter
    {
        // ---------------------------------------------------------------- Adhérent

        public static AdherentWafaSnapshot AdherentAjout(WafaCreationAdherent a) => new()
        {
            NUM_ADHERENT = a.referenceExterneAdherent,
            CNIE = a.cin,
            NOM = a.nom,
            PRENOM = a.prenom,
            DATE_NAISSANCE = Date(a.dateNaissance),
            GENRE = a.sexe,
            GSM = a.telephone,
            SECTEUR = a.secteur,
            SITUATION_ADHERENT = a.grade,
            DATE_OUVERTURE_DROIT = Date(a.dateAdhesion),
            RIB = a.rib,
            EMAIL = a.email,
            Situation = "A"
        };

        public static AdherentWafaSnapshot AdherentModification(WafaModificationAdherent m) => new()
        {
            NUM_ADHERENT = m.referenceExterneAdherent,
            DATE_NAISSANCE = Date(m.dateNaissance),
            GENRE = m.sexe,
            GSM = m.telephone,
            SECTEUR = m.secteur,
            SITUATION_ADHERENT = m.grade,
            RIB = m.rib,
            EMAIL = m.email,
            Situation = "A"
        };

        public static AdherentWafaSnapshot AdherentRadiation(WafaRadiationAdherent r) => new()
        {
            NUM_ADHERENT = r.referenceExterneAdherent,
            Situation = "D"
        };

        public static AdherentWafaSnapshot AdherentReconduction(WafaReconductionAdherent rc) => new()
        {
            NUM_ADHERENT = rc.referenceExterneAdherent,
            SECTEUR = rc.secteur,
            Situation = "A"
        };

        // ---------------------------------------------------------------- Conjoint

        public static ConjointWafaSnapshot ConjointAjout(WafaCreationBeneficiaire c) => new()
        {
            NUM_BENEFICIAIRE_CONJOINT = c.referenceExterneBeneficiaire,
            NUM_ADHERENT = c.referenceExterneAdherent,
            CNIE_CONJOINT = c.cin,
            NOM = c.nom,
            PRENOM = c.prenom,
            DATE_NAISSANCE = Date(c.dateNaissance),
            GENRE = c.sexe,
            DATE_OUVERTURE_DROIT = Date(c.dateAdhesion),
            VEUF_VE = c.veuf?.ToString(),
            Type_Beneficiaire = c.typeBeneficiaire,
            RIB = c.rib,
            EMAIL = c.email,
            Situation = "A"
        };

        public static ConjointWafaSnapshot ConjointModification(WafaModificationBeneficiaire m) => new()
        {
            NUM_BENEFICIAIRE_CONJOINT = m.referenceExterneBeneficiaire,
            CNIE_CONJOINT = m.cin,
            NOM = m.nom,
            PRENOM = m.prenom,
            DATE_NAISSANCE = Date(m.dateNaissance),
            GENRE = m.sexe,
            VEUF_VE = m.veuf?.ToString(),
            RIB = m.rib,
            EMAIL = m.email,
            Situation = "A"
        };

        public static ConjointWafaSnapshot ConjointRadiation(WafaRadiationBeneficiaire r) => new()
        {
            NUM_BENEFICIAIRE_CONJOINT = r.referenceExterneBeneficiaire,
            Situation = "D"
        };

        public static ConjointWafaSnapshot ConjointReconduction(WafaReconductionBeneficiaire rc) => new()
        {
            NUM_BENEFICIAIRE_CONJOINT = rc.referenceExterneBeneficiaire,
            Situation = "A"
        };

        // ---------------------------------------------------------------- Enfant

        public static EnfantWafaSnapshot EnfantAjout(WafaCreationBeneficiaire e) => new()
        {
            NUM_BENEFICIAIRE_ENFANT = e.referenceExterneBeneficiaire,
            NUM_ADHERENT = e.referenceExterneAdherent,
            NUM_BENEFICIAIRE_CONJOINT = e.referenceExterneConjoint,
            NOM = e.nom,
            PRENOM = e.prenom,
            DATE_NAISSANCE = Date(e.dateNaissance),
            GENRE = e.sexe,
            TYPE_ENFANT = e.typeEnfant,
            DATE_OUVERTURE_DROIT = Date(e.dateAdhesion),
            typeBeneficiaire = e.typeBeneficiaire,
            DATE_DEBUT_SCOLARITE = Date(e.dateDebutScolarite),
            DATE_FIN_SCOLARITE = Date(e.dateFinScolarite),
            Situation = "A"
        };

        public static EnfantWafaSnapshot EnfantModification(WafaModificationBeneficiaire m) => new()
        {
            NUM_BENEFICIAIRE_ENFANT = m.referenceExterneBeneficiaire,
            NUM_BENEFICIAIRE_CONJOINT = m.referenceExterneConjoint,
            NOM = m.nom,
            PRENOM = m.prenom,
            DATE_NAISSANCE = Date(m.dateNaissance),
            GENRE = m.sexe,
            TYPE_ENFANT = m.typeEnfant,
            DATE_DEBUT_SCOLARITE = Date(m.dateDebutScolarite),
            DATE_FIN_SCOLARITE = Date(m.dateFinScolarite),
            Situation = "A"
        };

        public static EnfantWafaSnapshot EnfantRadiation(WafaRadiationBeneficiaire r) => new()
        {
            NUM_BENEFICIAIRE_ENFANT = r.referenceExterneBeneficiaire,
            Situation = "D"
        };

        public static EnfantWafaSnapshot EnfantReconduction(WafaReconductionBeneficiaire rc) => new()
        {
            NUM_BENEFICIAIRE_ENFANT = rc.referenceExterneBeneficiaire,
            Situation = "A"
        };

        /// <summary>Dates du payload WAFA (jj/mm/aaaa) ; null si absentes ou mal formées.</summary>
        private static DateTime? Date(string? valeur) =>
            DateTime.TryParseExact(valeur, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    }
}
