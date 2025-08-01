using System.Runtime.Serialization;
using System.ComponentModel.DataAnnotations;

namespace WcfBeneficiaryService.Models
{
    public class Beneficiaires_ONCF_ALL
    {
        public int Id { get; set; } // Clé primaire pour EF


        public string? NumeroBeneficiaire { get; set; }


        public string? NumeroIdentite { get; set; }
        public string? Civilite { get; set; }


        public string? NomFr { get; set; }


        public string? PrenomFr { get; set; }


        public string? NomAr { get; set; }


        public string? PrenomAr { get; set; }


        public string? DateNaissance { get; set; }


        public string? Situation { get; set; }


        public string? TypeIdentite { get; set; }


        public string? TypeAdherent { get; set; }


        public string? Adresse { get; set; }


        public string? Ville { get; set; }


        public string? Email { get; set; }


        public string? Tel { get; set; }


        public string? NumeroBeneficiaireParent { get; set; }


        public string? DateDebutValidite { get; set; }


        public string? DateFinValidite { get; set; }
    }
}