using System.Text.Json.Serialization;

namespace AdherentSyncApp.Models.Wafa
{
    // Contrats de l'API WAFA ASSURANCE (documentation_API_Echange_FM6POSEF_WAFA v10).
    // Les noms de propriétés sont ceux de l'API (camelCase), les dates au format jj/mm/aaaa.
    // Les champs null ne sont pas envoyés : pour une modification, WAFA conserve alors la valeur existante.

    /// <summary>POST /adherents</summary>
    public class WafaCreationAdherent
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string cin { get; set; } = "";
        public string nom { get; set; } = "";
        public string prenom { get; set; } = "";
        public string dateNaissance { get; set; } = "";
        public string sexe { get; set; } = "";            // H / F
        public string? telephone { get; set; }
        public string secteur { get; set; } = "";         // PUBLIC / PRIVE
        public string dateAdhesion { get; set; } = "";    // date d'ouverture des droits
        public string grade { get; set; } = "";           // A (actif) / R (retraité) / D (décédé)
        public string? rib { get; set; }
        public string? email { get; set; }
    }

    /// <summary>PUT /adherents (v11 : referenceExterneAdherent obligatoire dans le corps)</summary>
    public class WafaModificationAdherent
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string? dateNaissance { get; set; }
        public string? sexe { get; set; }
        public string? telephone { get; set; }
        public string? grade { get; set; }
        public string? secteur { get; set; }                  // seulement s'il a changé (sinon DIM_PTN_026)
        public string? dateModificationSecteur { get; set; }  // seulement si le secteur a changé
        public string? rib { get; set; }
        public string? email { get; set; }
    }

    /// <summary>PUT /adherents/radiation</summary>
    public class WafaRadiationAdherent
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string dateRadiation { get; set; } = "";
        public string codeMotif { get; set; } = "";       // MUTATION, DECES, DEPART, SORTIE, ERREUR_CREATION, DOUBLE_CREATION
    }

    /// <summary>PUT /adherents/reconduction</summary>
    public class WafaReconductionAdherent
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string dateReconduction { get; set; } = "";
        public string codeMotif { get; set; } = "";       // ERREUR_RADIATION, READHESION, PAIEMENT_PRIME
        public string secteur { get; set; } = "";         // obligatoire en v10
    }

    /// <summary>
    /// POST /adherents/beneficiaires. Schéma choisi par typeBeneficiaire :
    ///  - CONJOINT : veuf obligatoire ; cin, rib, email facultatifs ;
    ///  - ENFANT   : referenceExterneConjoint et typeEnfant obligatoires ; scolarité facultative.
    /// </summary>
    public class WafaCreationBeneficiaire
    {
        public string referenceExterneBeneficiaire { get; set; } = "";
        public string referenceExterneAdherent { get; set; } = "";
        public string typeBeneficiaire { get; set; } = "";  // CONJOINT / ENFANT
        public string dateAdhesion { get; set; } = "";
        public string dateNaissance { get; set; } = "";
        public string nom { get; set; } = "";
        public string prenom { get; set; } = "";
        public string sexe { get; set; } = "";

        // Conjoint
        public int? veuf { get; set; }
        public string? cin { get; set; }
        public string? telephone { get; set; }
        public string? rib { get; set; }
        public string? email { get; set; }

        // Enfant
        public string? referenceExterneConjoint { get; set; }
        public string? typeEnfant { get; set; }             // NORMAL, ADOPTE, MORT_NE, HANDICAPE
        public string? dateDebutScolarite { get; set; }
        public string? dateFinScolarite { get; set; }
    }

    /// <summary>
    /// PUT /adherents/beneficiaires. referenceExterneAdherent et referenceExterneBeneficiaire obligatoires dans le corps.
    /// Conjoint : cin, nom, prenom, dateNaissance, sexe, veuf, rib, email, telephone.
    /// Enfant : referenceExterneConjoint, nom, prenom, dateNaissance, sexe, typeEnfant, scolarité.
    /// </summary>
    public class WafaModificationBeneficiaire
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string referenceExterneBeneficiaire { get; set; } = "";
        public string? telephone { get; set; }
        public string? cin { get; set; }
        public int? veuf { get; set; }
        public string? nom { get; set; }
        public string? prenom { get; set; }
        public string? dateNaissance { get; set; }
        public string? referenceExterneConjoint { get; set; }
        public string? sexe { get; set; }
        public string? typeEnfant { get; set; }
        public string? rib { get; set; }
        public string? email { get; set; }
        public string? dateDebutScolarite { get; set; }
        public string? dateFinScolarite { get; set; }
    }

    /// <summary>PUT /adherents/beneficiaires/radiation</summary>
    public class WafaRadiationBeneficiaire
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string referenceExterneBeneficiaire { get; set; } = "";
        public string dateRadiation { get; set; } = "";
        public string codeMotif { get; set; } = "";       // conjoint : ERREUR_CREATION, DECES, DIVORCE ; enfant : ERREUR_CREATION, DECES
        public int? veuf { get; set; }                    // obligatoire pour un conjoint, absent pour un enfant
    }

    /// <summary>PUT /adherents/beneficiaires/reconduction</summary>
    public class WafaReconductionBeneficiaire
    {
        public string referenceExterneAdherent { get; set; } = "";
        public string referenceExterneBeneficiaire { get; set; } = "";
        public string? referenceExterneConjoint { get; set; } // obligatoire pour un enfant
        public string dateReconduction { get; set; } = "";
        public string codeMotif { get; set; } = "";       // ERREUR_RADIATION, MARIAGE
        public int? veuf { get; set; }                    // obligatoire pour un conjoint
        public string? secteur { get; set; }
    }

    /// <summary>Corps des réponses 400 (InvalidResourceException).</summary>
    public class WafaErreur
    {
        public string? code { get; set; }
        public string? message { get; set; }
    }

    /// <summary>Requête prête à être envoyée : méthode, chemin relatif et corps.</summary>
    public class WafaRequete
    {
        public HttpMethod Methode { get; set; } = HttpMethod.Post;
        public string Chemin { get; set; } = "";
        public object Corps { get; set; } = new();
        /// <summary>Libellé de l'opération WAFA (ex. CreationAdherent), pour les logs et la traçabilité.</summary>
        public string Operation { get; set; } = "";
    }

    /// <summary>Résultat d'un appel à l'API WAFA.</summary>
    public class WafaResultat
    {
        public bool Succes { get; set; }
        public int StatutHttp { get; set; }
        public string? CodeErreur { get; set; }      // DIM_PTN_xxx ou code technique
        public string? MessageErreur { get; set; }
        public string? CorpsReponse { get; set; }
        /// <summary>Vrai si l'erreur est technique (réseau, 5xx, 401...) et peut réussir plus tard sans correction des données.</summary>
        public bool ErreurTechnique { get; set; }
    }
}
