using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;

namespace OncfConnector.Models
{
    public static class PayloadConverter
    {

        public static AddBeneficiaryBody ConvertToOncfBeneficiary(JsonElement payload, string action, ILogger logger)
        {
            var beneficiary = new AddBeneficiaryBody();
            action = action?.ToLower();

            try
            {
                // Helper method to get string value from JsonElement (handles String or Number)
                static string GetStringOrNumber(JsonElement element)
                {
                    if (element.ValueKind == JsonValueKind.String)
                        return element.GetString();
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
                        return number.ToString();
                    return null;
                }

                // Numéro Bénéficiaire (toujours requis)
                beneficiary.numerobeneficiaire = payload.GetProperty("NumeroAdherent").GetString()?.Replace("/", "");
               
       

                // Pour ajout/modification, conversion complète
                beneficiary.nomfr = payload.GetProperty("Nom").GetString()?.TrimStart(); ;
                beneficiary.prenomfr = payload.GetProperty("Prenom").GetString()?.TrimStart(); ;
                beneficiary.nomar = payload.GetProperty("NomArabe").GetString()?.TrimStart(); ;
                beneficiary.prenomar = payload.GetProperty("PrenomArabe").GetString()?.TrimStart(); ;

                // Civilite (convertir l'ID en code ONCF si nécessaire)
                beneficiary.civilite = GetOncfCiviliteCode(payload.GetProperty("CiviliteID").GetString());

                // Date de naissance
                if (payload.TryGetProperty("DateNaissance", out var dateNaissanceProp) &&
                    DateTime.TryParse(dateNaissanceProp.GetString(), out var dateNaissance))
                {
                    var rawDate = dateNaissanceProp.GetString();
                    if (DateTime.TryParseExact(
                        rawDate,
                        new[] { "MMM dd yyyy hh:mmtt", "MMM d yyyy hh:mmtt" },  // Exemple : "Sep 9 1995 12:00AM"
                        new CultureInfo("en-US"),
                        DateTimeStyles.None,
                        out var dateNaissancex))
                    {
                        beneficiary.dateNaissance = FormatDateForOncf(dateNaissancex);
                    }
                    else if (DateTime.TryParse(rawDate, new CultureInfo("fr-FR"), DateTimeStyles.None, out dateNaissance))
                    {
                        beneficiary.dateNaissance = FormatDateForOncf(dateNaissance);
                    }
                    else
                    {
                        throw new InvalidOperationException("DateNaissance invalide la date 1 est" + dateNaissanceProp + "la date formaté est" + beneficiary.dateNaissance);
                    }

                    // Type Adhérent
                    beneficiary.typeadherent = payload.GetProperty("TypeAdherentId").GetInt32().ToString();

                    // Gestion des identifiants
                    if (beneficiary.typeadherent == "3") // Enfant sans CIN
                    {
                        beneficiary.numeroidentite = "غير متوفر";
                        beneficiary.typeidentite = "4";
                    }
                    else
                    {
                        beneficiary.numeroidentite = payload.GetProperty("CIN").GetString();
                        beneficiary.typeidentite = payload.GetProperty("TypeIdentiteId").GetInt32().ToString();
                    }

                    // Adresse et ville
                    beneficiary.adresse = payload.GetProperty("Adresse").GetString();
                    if (payload.TryGetProperty("IdVille", out var villeId) &&
                        villeId.ValueKind == JsonValueKind.Number &&
                        villeId.TryGetInt32(out var villeIdValue))
                    {
                        beneficiary.ville = villeIdValue.ToString();
                    }

                    // Contacts
                    beneficiary.email = payload.GetProperty("Email").GetString();
                    beneficiary.tel = NormalizeGsm(payload.GetProperty("GSM").GetString());

                    // Pour les ayants droit (conjoint/enfant)
                    if (beneficiary.typeadherent == "2" || beneficiary.typeadherent == "3")
                    {
                        beneficiary.numeroBeneficiareParent = payload.GetProperty("NumeroAdherentParent").GetString()?.Replace("/", "");
                    }

                    // Dates de validité
                    if (payload.TryGetProperty("DateEnvoi", out var dateDebutProp) &&
                        DateTime.TryParse(dateDebutProp.GetString(), out var dateDebut))
                    {
                        beneficiary.dateDebutValidite = FormatDateForOncf(dateDebut);
                    }
                    else
                    {
                        beneficiary.dateDebutValidite = FormatDateForOncf(DateTime.Now); // Date actuelle par défaut
                    }

                    if (payload.TryGetProperty("DateFinValiditeTitre", out var dateFinProp) &&
                        DateTime.TryParse(dateFinProp.GetString(), out var dateFin))
                    {
                        beneficiary.dateFinValidite = FormatDateForOncf(dateFin);
                    }
                    else
                    {
                        throw new InvalidOperationException("DateFinValiditeTitre est obligatoire");
                    }
                }

                return beneficiary;
                
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erreur lors de la conversion du payload");
                throw new InvalidOperationException($"Erreur de conversion: {ex.Message}", ex);
            }
        }


        public static UpdateBeneficiaryBody ConvertToOncfBeneficiaryup(JsonElement payload, string action, ILogger logger)
        {
            var beneficiary = new UpdateBeneficiaryBody();
            action = action?.ToLower();

            try
            {
                // Helper method to get string value from JsonElement (handles String or Number)
                static string GetStringOrNumber(JsonElement element)
                {
                    if (element.ValueKind == JsonValueKind.String)
                        return element.GetString();
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
                        return number.ToString();
                    return null;
                }

                // Numéro Bénéficiaire (toujours requis)
                beneficiary.numeroBeneficiaire = payload.GetProperty("NumeroAdherent").GetString()?.Replace("/", "");

                // Pour désactivation, seul le numéro est nécessaire
                if (action == "desactivation")
                    return beneficiary;

                // Pour réactivation, besoin du numéro et de la date de fin de validité
                if (action == "reactivation")
                {
                    if (payload.TryGetProperty("DateFinValiditeTitre", out var dateFinValiditeProp) &&
                        DateTime.TryParse(dateFinValiditeProp.GetString(), out var dateFinValidite))
                    {
                        beneficiary.dateFinValidite = FormatDateForOncf(dateFinValidite);
                    }
                    else
                    {
                        throw new InvalidOperationException("DateFinValiditeTitre est obligatoire pour la réactivation");
                    }
                    return beneficiary;
                }

                // Pour ajout/modification, conversion complète
                beneficiary.nomfr = payload.GetProperty("Nom").GetString()?.TrimStart(); ;
                beneficiary.prenomfr = payload.GetProperty("Prenom").GetString()?.TrimStart(); ;
                beneficiary.nomar = payload.GetProperty("NomArabe").GetString()?.TrimStart(); ;
                beneficiary.prenomar = payload.GetProperty("PrenomArabe").GetString()?.TrimStart();

                // Civilite (convertir l'ID en code ONCF si nécessaire)
                beneficiary.civilite = GetOncfCiviliteCode(payload.GetProperty("CiviliteID").GetString());

                // Date de naissance
                if (payload.TryGetProperty("DateNaissance", out var dateNaissanceProp) &&
                    DateTime.TryParse(dateNaissanceProp.GetString(), out var dateNaissance))
                {
                    beneficiary.dateNaissance = FormatDateForOncf(dateNaissance);
                }
                else
                {
                    throw new InvalidOperationException("DateNaissance invalide");
                }

                // Type Adhérent
                beneficiary.typeadherent = payload.GetProperty("TypeAdherentId").GetInt32().ToString();

                // Gestion des identifiants
                if (beneficiary.typeadherent == "3") // Enfant sans CIN
                {
                    beneficiary.numeroidentite = "غير متوفر";
                    beneficiary.typeidentite = "4";
                }
                else
                {
                    beneficiary.numeroidentite = payload.GetProperty("CIN").GetString();
                    beneficiary.typeidentite = payload.GetProperty("TypeIdentiteId").GetInt32().ToString();
                }

                // Adresse et ville
                beneficiary.adresse = payload.GetProperty("Adresse").GetString();
                if (payload.TryGetProperty("IdVille", out var villeId) &&
                    villeId.ValueKind == JsonValueKind.Number &&
                    villeId.TryGetInt32(out var villeIdValue))
                {
                    beneficiary.ville = villeIdValue.ToString();
                }

                // Contacts
                beneficiary.email = payload.GetProperty("Email").GetString();
                beneficiary.tel = NormalizeGsm(payload.GetProperty("GSM").GetString());

                // Pour les ayants droit (conjoint/enfant)
                if (beneficiary.typeadherent == "2" || beneficiary.typeadherent == "3")
                {
                    beneficiary.numeroBeneficiareParent = payload.GetProperty("NumeroAdherentParent").GetString()?.Replace("/", "");
                }

                // Dates de validité
                if (payload.TryGetProperty("DateEnvoi", out var dateDebutProp) &&
                    DateTime.TryParse(dateDebutProp.GetString(), out var dateDebut))
                {
                    beneficiary.dateDebutValidite = FormatDateForOncf(dateDebut);
                }
                else
                {
                    beneficiary.dateDebutValidite = FormatDateForOncf(DateTime.Now); // Date actuelle par défaut
                }

                if (payload.TryGetProperty("DateFinValiditeTitre", out var dateFinProp) &&
                    DateTime.TryParse(dateFinProp.GetString(), out var dateFin))
                {
                    beneficiary.dateFinValidite = FormatDateForOncf(dateFin);
                }
                else
                {
                    throw new InvalidOperationException("DateFinValiditeTitre est obligatoire");
                }

                return beneficiary;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erreur lors de la conversion du payload");
                throw new InvalidOperationException($"Erreur de conversion: {ex.Message}", ex);
            }
        }

        public static DesactivateBeneficiaryBody ConvertToOncfBeneficiarydesactivate(JsonElement payload, string action, ILogger logger)
        {
            var beneficiary = new DesactivateBeneficiaryBody();
            action = action?.ToLower();

            try
            {
                // Helper method to get string value from JsonElement (handles String or Number)
                static string GetStringOrNumber(JsonElement element)
                {
                    if (element.ValueKind == JsonValueKind.String)
                        return element.GetString();
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
                        return number.ToString();
                    return null;
                }

                // Numéro Bénéficiaire (toujours requis)
                beneficiary.NumeroBeneficiaire = payload.GetProperty("NumeroAdherent").GetString()?.Replace("/", "");

         
                    return beneficiary;

            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erreur lors de la conversion du payload");
                throw new InvalidOperationException($"Erreur de conversion: {ex.Message}", ex);
            }
        }

        public static ActivateBeneficiaryBody ConvertToOncfBeneficiaryactivate(JsonElement payload, string action, ILogger logger)
        {
            var beneficiary = new ActivateBeneficiaryBody();
            action = action?.ToLower();

            try
            {
                // Helper method to get string value from JsonElement (handles String or Number)
                static string GetStringOrNumber(JsonElement element)
                {
                    if (element.ValueKind == JsonValueKind.String)
                        return element.GetString();
                    if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var number))
                        return number.ToString();
                    return null;
                }

                beneficiary.NumeroBeneficiaire = payload.GetProperty("NumeroAdherent").GetString()?.Replace("/", "");

                    if (payload.TryGetProperty("DateFinValiditeTitre", out var dateFinValiditeProp) &&
                        DateTime.TryParse(dateFinValiditeProp.GetString(), out var dateFinValidite))
                    {
                        beneficiary.datefinvalidite = FormatDateForOncf(dateFinValidite);
                    }
                    else
                    {
                        throw new InvalidOperationException("DateFinValiditeTitre est obligatoire pour la réactivation");
                    }
                    return beneficiary;
           
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erreur lors de la conversion du payload");
                throw new InvalidOperationException($"Erreur de conversion: {ex.Message}", ex);
            }
        }


        private static string FormatDateForOncf(DateTime date)
        {
            // Format: "yyyy-MM-dd'T'HH:mm:ss+01:00" (heure Maroc)
            return date.ToString("yyyy-MM-dd'T'HH:mm:ss+01:00");
        }

        private static string GetOncfCiviliteCode(string civiliteId)
        {
            // Mappage des ID de civilité vers les codes ONCF
            return civiliteId switch
            {
                "1" => "M",  // Monsieur
                "2" => "Mme", // Madame
                "3" => "Mlle", // Mademoiselle
                _ => "M"      // Par défaut
            };
        }
        public static string? NormalizeGsm(string? gsm)
        {
            if (string.IsNullOrWhiteSpace(gsm))
                return null;

            gsm = gsm.Trim();
            if (gsm.StartsWith("0"))
                return "+212 " + gsm.Substring(1);

            return gsm;
        }
    }
}