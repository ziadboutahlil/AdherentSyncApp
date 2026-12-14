using System.Globalization;
using System.Text;
using System.Text.Json;
using AdherentSyncApp.Models.Wafa;

namespace AdherentSyncApp.Services.Wafa
{
    /// <summary>Données du payload insuffisantes ou invalides pour construire l'appel WAFA.</summary>
    public class WafaConversionException : Exception
    {
        public WafaConversionException(string message) : base(message) { }
    }

    public enum TypePersonneWafa { Adherent, Conjoint, Enfant }

    /// <summary>
    /// Transforme le payload d'historisation (même JSON que pour ONCF) en requête WAFA.
    /// Opérations Fondation -> WAFA :
    ///   ajout          -> création
    ///   modification   -> modification
    ///   desactivation  -> radiation
    ///   reactivation   -> reconduction
    /// Chaque opération existe pour l'adhérent, le conjoint et l'enfant (12 cas d'utilisation).
    /// Contrats alignés sur le YAML WAFA v10 (création de bénéficiaire unique avec typeBeneficiaire, scolarité,
    /// veuf obligatoire en radiation / reconduction de conjoint, secteur obligatoire en reconduction d'adhérent).
    /// </summary>
    public static class WafaPayloadConverter
    {
        private const string FormatDateWafa = "dd/MM/yyyy";

        private static readonly string[] MotifsRadiationAdherent = { "MUTATION", "DECES", "DEPART", "SORTIE", "ERREUR_CREATION", "DOUBLE_CREATION" };
        private static readonly string[] MotifsRadiationConjoint = { "ERREUR_CREATION", "DECES", "DIVORCE" };
        private static readonly string[] MotifsRadiationEnfant = { "ERREUR_CREATION", "DECES" };
        private static readonly string[] MotifsReconductionAdherent = { "ERREUR_RADIATION", "READHESION", "PAIEMENT_PRIME" };
        private static readonly string[] MotifsReconductionBeneficiaire = { "ERREUR_RADIATION", "MARIAGE" };

        public static WafaRequete Convertir(string action, JsonElement payload)
        {
            var type = DeterminerType(payload);
            var ctx = new Contexte(payload);

            return (action?.Trim().ToLowerInvariant(), type) switch
            {
                ("ajout", TypePersonneWafa.Adherent) => CreationAdherent(ctx),
                ("ajout", _) => CreationBeneficiaire(ctx, type),
                ("modification", TypePersonneWafa.Adherent) => ModificationAdherent(ctx),
                ("modification", _) => ModificationBeneficiaire(ctx, type),
                ("desactivation", TypePersonneWafa.Adherent) => RadiationAdherent(ctx),
                ("desactivation", _) => RadiationBeneficiaire(ctx, type),
                ("reactivation", TypePersonneWafa.Adherent) => ReconductionAdherent(ctx),
                ("reactivation", _) => ReconductionBeneficiaire(ctx, type),
                _ => throw new WafaConversionException($"Action non supportée pour WAFA : {action}")
            };
        }

        /// <summary>TypeAdherentId : 1 = adhérent, 2 = conjoint, 3 = enfant (même codification que le connecteur ONCF).</summary>
        public static TypePersonneWafa DeterminerType(JsonElement payload)
        {
            var id = Texte(payload, "TypeAdherentId");
            if (id == "2") return TypePersonneWafa.Conjoint;
            if (id == "3") return TypePersonneWafa.Enfant;
            if (id == "1") return TypePersonneWafa.Adherent;

            var libelle = Normaliser(Texte(payload, "TypeAdherent"));
            if (libelle.Contains("CONJOINT")) return TypePersonneWafa.Conjoint;
            if (libelle.Contains("ENFANT")) return TypePersonneWafa.Enfant;
            return TypePersonneWafa.Adherent;
        }

        // ---------------------------------------------------------------- Adhérent

        private static WafaRequete CreationAdherent(Contexte c)
        {
            var corps = new WafaCreationAdherent
            {
                referenceExterneAdherent = c.Requis("referenceExterneAdherent", c.RefPersonne),
                cin = c.Requis("cin", Texte(c.P, "CIN")),
                nom = c.Requis("nom", Texte(c.P, "Nom")),
                prenom = c.Requis("prenom", Texte(c.P, "Prenom")),
                dateNaissance = c.Requis("dateNaissance", DateWafa(c.P, "DateNaissance")),
                sexe = c.Requis("sexe", Sexe(c.P)),
                telephone = Telephone(c.P),
                secteur = c.Requis("secteur", Secteur(c.P)),
                dateAdhesion = c.Requis("dateAdhesion", DateOuvertureDroit(c.P, TypePersonneWafa.Adherent)),
                grade = c.Requis("grade", Grade(c.P)),
                rib = Rib(c.P),
                email = Texte(c.P, "Email")
            };
            c.VerifierChampsRequis();
            return new WafaRequete { Operation = "CreationAdherent", Methode = HttpMethod.Post, Chemin = "adherents", Corps = corps };
        }

        private static WafaRequete ModificationAdherent(Contexte c)
        {
            var reference = c.Requis("referenceExterneAdherent", c.RefPersonne);
            c.VerifierChampsRequis();
            // Le secteur n'est envoyé qu'avec sa date de changement : un secteur inchangé fait rejeter
            // toute la modification par WAFA (DIM_PTN_026). AdherentSqlApi ne fournit la date que si le secteur a changé.
            var dateSecteur = DateWafa(c.P, "DateModificationSecteur");
            var secteur = dateSecteur != null ? Secteur(c.P) : null;
            // Champs null = non transmis : WAFA conserve la valeur existante (règle de gestion UC04).
            var corps = new WafaModificationAdherent
            {
                dateNaissance = DateWafa(c.P, "DateNaissance"),
                sexe = Sexe(c.P),
                telephone = Telephone(c.P),
                grade = Grade(c.P),
                secteur = secteur,
                dateModificationSecteur = secteur != null ? dateSecteur : null,
                rib = Rib(c.P),
                email = Texte(c.P, "Email")
            };
            return new WafaRequete { Operation = "ModificationAdherent", Methode = HttpMethod.Put, Chemin = $"adherents/{Uri.EscapeDataString(reference)}", Corps = corps };
        }

        private static WafaRequete RadiationAdherent(Contexte c)
        {
            var corps = new WafaRadiationAdherent
            {
                referenceExterneAdherent = c.Requis("referenceExterneAdherent", c.RefPersonne),
                dateRadiation = c.Requis("dateRadiation", DateRadiation(c.P)),
                codeMotif = c.Requis("codeMotif", Motif(c.P, "MotifRadiation", MotifsRadiationAdherent))
            };
            c.VerifierChampsRequis();
            return new WafaRequete { Operation = "RadiationAdherent", Methode = HttpMethod.Put, Chemin = $"adherents/{Uri.EscapeDataString(corps.referenceExterneAdherent)}/radiation", Corps = corps };
        }

        private static WafaRequete ReconductionAdherent(Contexte c)
        {
            var corps = new WafaReconductionAdherent
            {
                referenceExterneAdherent = c.Requis("referenceExterneAdherent", c.RefPersonne),
                // Règle UC10 : la date de reconduction est la date d'envoi.
                dateReconduction = c.Requis("dateReconduction", DateReconduction(c.P)),
                codeMotif = c.Requis("codeMotif", Motif(c.P, "MotifReconduction", MotifsReconductionAdherent)),
                secteur = c.Requis("secteur", Secteur(c.P))
            };
            c.VerifierChampsRequis();
            return new WafaRequete { Operation = "ReconductionAdherent", Methode = HttpMethod.Put, Chemin = $"adherents/{Uri.EscapeDataString(corps.referenceExterneAdherent)}/reconduction", Corps = corps };
        }

        // ---------------------------------------------------------------- Bénéficiaire (conjoint / enfant)

        private static WafaRequete CreationBeneficiaire(Contexte c, TypePersonneWafa type)
        {
            var estEnfant = type == TypePersonneWafa.Enfant;
            var corps = new WafaCreationBeneficiaire
            {
                referenceExterneBeneficiaire = c.Requis("referenceExterneBeneficiaire", c.RefPersonne),
                referenceExterneAdherent = c.Requis("referenceExterneAdherent", c.RefParent),
                typeBeneficiaire = estEnfant ? "ENFANT" : "CONJOINT",
                dateAdhesion = c.Requis("dateAdhesion", DateOuvertureDroit(c.P, type)),
                dateNaissance = c.Requis("dateNaissance", DateWafa(c.P, "DateNaissance")),
                nom = c.Requis("nom", Texte(c.P, "Nom")),
                prenom = c.Requis("prenom", Texte(c.P, "Prenom")),
                sexe = c.Requis("sexe", Sexe(c.P))
            };
            if (estEnfant)
            {
                corps.referenceExterneConjoint = c.Requis("referenceExterneConjoint", c.RefConjoint);
                corps.typeEnfant = TypeEnfant(c.P);
                corps.dateDebutScolarite = DateWafa(c.P, "DateDebutScolarite");
                corps.dateFinScolarite = DateWafa(c.P, "DateFinScolarite");
            }
            else
            {
                corps.veuf = Veuf(c.P);
                corps.cin = Texte(c.P, "CIN");
                corps.rib = Rib(c.P);
                corps.email = Texte(c.P, "Email");
            }
            c.VerifierChampsRequis();
            return new WafaRequete
            {
                Operation = estEnfant ? "CreationBeneficiaireEnfant" : "CreationBeneficiaireConjoint",
                Methode = HttpMethod.Post,
                Chemin = $"adherents/{Uri.EscapeDataString(corps.referenceExterneAdherent)}/beneficiaires",
                Corps = corps
            };
        }

        private static WafaRequete ModificationBeneficiaire(Contexte c, TypePersonneWafa type)
        {
            var estEnfant = type == TypePersonneWafa.Enfant;
            var refBenef = c.Requis("referenceExterneBeneficiaire", c.RefPersonne);
            var refAdh = c.Requis("referenceExterneAdherent", c.RefParent);
            c.VerifierChampsRequis();
            var corps = new WafaModificationBeneficiaire
            {
                nom = Texte(c.P, "Nom"),
                prenom = Texte(c.P, "Prenom"),
                dateNaissance = DateWafa(c.P, "DateNaissance"),
                sexe = Sexe(c.P)
            };
            if (estEnfant)
            {
                corps.referenceExterneConjoint = c.RefConjoint;
                // Modification : typeEnfant n'est envoyé que s'il est renseigné (sinon WAFA garde sa valeur).
                corps.typeEnfant = TypeEnfantSiRenseigne(c.P);
                corps.dateDebutScolarite = DateWafa(c.P, "DateDebutScolarite");
                corps.dateFinScolarite = DateWafa(c.P, "DateFinScolarite");
            }
            else
            {
                corps.cin = Texte(c.P, "CIN");
                corps.veuf = Indicateur(c.P, "Veuf");
                corps.rib = Rib(c.P);
                corps.email = Texte(c.P, "Email");
            }
            return new WafaRequete
            {
                Operation = estEnfant ? "ModificationBeneficiaireEnfant" : "ModificationBeneficiaireConjoint",
                Methode = HttpMethod.Put,
                Chemin = $"adherents/{Uri.EscapeDataString(refAdh)}/beneficiaires/{Uri.EscapeDataString(refBenef)}",
                Corps = corps
            };
        }

        private static WafaRequete RadiationBeneficiaire(Contexte c, TypePersonneWafa type)
        {
            var estEnfant = type == TypePersonneWafa.Enfant;
            var refAdh = c.Requis("referenceExterneAdherent", c.RefParent);
            var corps = new WafaRadiationBeneficiaire
            {
                referenceExterneBeneficiaire = c.Requis("referenceExterneBeneficiaire", c.RefPersonne),
                dateRadiation = c.Requis("dateRadiation", DateRadiation(c.P)),
                codeMotif = c.Requis("codeMotif", Motif(c.P, "MotifRadiation", estEnfant ? MotifsRadiationEnfant : MotifsRadiationConjoint)),
                // v10 : veuf obligatoire pour un conjoint, non utilisé pour un enfant.
                veuf = estEnfant ? null : Veuf(c.P)
            };
            c.VerifierChampsRequis();
            return new WafaRequete
            {
                Operation = estEnfant ? "RadiationBeneficiaireEnfant" : "RadiationBeneficiaireConjoint",
                Methode = HttpMethod.Put,
                Chemin = $"adherents/{Uri.EscapeDataString(refAdh)}/beneficiaires/{Uri.EscapeDataString(corps.referenceExterneBeneficiaire)}/radiation",
                Corps = corps
            };
        }

        private static WafaRequete ReconductionBeneficiaire(Contexte c, TypePersonneWafa type)
        {
            var estEnfant = type == TypePersonneWafa.Enfant;
            var refAdh = c.Requis("referenceExterneAdherent", c.RefParent);
            var corps = new WafaReconductionBeneficiaire
            {
                referenceExterneBeneficiaire = c.Requis("referenceExterneBeneficiaire", c.RefPersonne),
                dateReconduction = c.Requis("dateReconduction", DateReconduction(c.P)),
                codeMotif = c.Requis("codeMotif", Motif(c.P, "MotifReconduction", MotifsReconductionBeneficiaire)),
                // v10 : veuf obligatoire pour un conjoint ; conjoint de rattachement obligatoire pour un enfant.
                veuf = estEnfant ? null : Veuf(c.P),
                referenceExterneConjoint = estEnfant ? c.Requis("referenceExterneConjoint", c.RefConjoint) : null
            };
            c.VerifierChampsRequis();
            return new WafaRequete
            {
                Operation = estEnfant ? "ReconductionBeneficiaireEnfant" : "ReconductionBeneficiaireConjoint",
                Methode = HttpMethod.Put,
                Chemin = $"adherents/{Uri.EscapeDataString(refAdh)}/beneficiaires/{Uri.EscapeDataString(corps.referenceExterneBeneficiaire)}/reconduction",
                Corps = corps
            };
        }

        // ---------------------------------------------------------------- Règles de calcul

        /// <summary>
        /// Date d'ouverture des droits. Priorité au champ DateOuvertureDroit s'il est fourni par la base, sinon :
        ///  - adhérent : DateAdhesion, à défaut DateEnvoie ;
        ///  - conjoint : la plus tardive entre la date de l'adhérent et DateMariage (UC02) ;
        ///  - enfant : la plus tardive entre la date de l'adhérent et la date de naissance (UC03).
        /// </summary>
        private static string? DateOuvertureDroit(JsonElement p, TypePersonneWafa type)
        {
            var explicite = LireDate(p, "DateOuvertureDroit");
            if (explicite.HasValue) return explicite.Value.ToString(FormatDateWafa);

            var baseDate = LireDate(p, "DateAdhesion") ?? LireDate(p, "DateEnvoie");
            if (!baseDate.HasValue) return null;

            var date = baseDate.Value;
            var limite = type switch
            {
                TypePersonneWafa.Conjoint => LireDate(p, "DateMariage"),
                TypePersonneWafa.Enfant => LireDate(p, "DateNaissance"),
                _ => null
            };
            if (limite.HasValue && limite.Value > date) date = limite.Value;
            return date.ToString(FormatDateWafa);
        }

        private static string? DateReconduction(JsonElement p) =>
            DateWafa(p, "DateReconduction") ?? DateWafa(p, "DateEnvoie") ?? Aujourdhui();

        /// <summary>Veuf(ve) : 1 / 0 fourni par la base, sinon déduit de la situation du conjoint (obligatoire chez WAFA).</summary>
        private static int Veuf(JsonElement p) => Indicateur(p, "Veuf") ?? VeufDepuisSituation(p);

        private static string? DateRadiation(JsonElement p) =>
            DateWafa(p, "DateRadiation") ?? DateWafa(p, "DateFinAdhesion") ?? DateWafa(p, "DateEnvoie") ?? Aujourdhui();

        private static string? Sexe(JsonElement p)
        {
            foreach (var champ in new[] { "Genre", "Civilite" })
            {
                var v = Normaliser(Texte(p, champ)).TrimEnd('.');
                if (v.Length == 0) continue;
                if (v.StartsWith("MME") || v.StartsWith("MLLE") || v.StartsWith("MADAME") || v.StartsWith("F")) return "F";
                if (v == "M" || v.StartsWith("H") || v.StartsWith("MASC") || v.StartsWith("MONSIEUR") || v.StartsWith("MR")) return "H";
            }
            return null;
        }

        /// <summary>Situation de l'adhérent : A (actif), R (retraité), D (décédé).</summary>
        private static string? Grade(JsonElement p)
        {
            foreach (var champ in new[] { "SituationAdherent", "Statut" })
            {
                var v = Normaliser(Texte(p, champ));
                if (v.Length == 0) continue;
                if (v == "A" || v.StartsWith("ACTI")) return "A";
                if (v == "R" || v.StartsWith("RETRAIT")) return "R";
                if (v == "D" || v.StartsWith("DECED")) return "D";
            }
            return null;
        }

        private static string? Secteur(JsonElement p)
        {
            foreach (var champ in new[] { "Secteur", "TypeEtabConvent" })
            {
                var v = Normaliser(Texte(p, champ));
                if (v.Contains("PRIV")) return "PRIVE";
                if (v.Contains("PUBLI")) return "PUBLIC";
            }
            return null;
        }

        private static string TypeEnfant(JsonElement p)
        {
            if (Indicateur(p, "Handicape") == 1) return "HANDICAPE";
            var v = Normaliser(Texte(p, "TypeEnfant"));
            if (v.Contains("HANDICAP")) return "HANDICAPE";
            if (v.Contains("ADOPT")) return "ADOPTE";
            if (v.Contains("MORT")) return "MORT_NE";
            return "NORMAL";
        }

        /// <summary>Type d'enfant pour une modification : null si aucune information (WAFA conserve la valeur existante).</summary>
        private static string? TypeEnfantSiRenseigne(JsonElement p)
        {
            if (Indicateur(p, "Handicape") == 1) return "HANDICAPE";
            return Normaliser(Texte(p, "TypeEnfant")).Length == 0 ? null : TypeEnfant(p);
        }

        private static int VeufDepuisSituation(JsonElement p) =>
            Normaliser(Texte(p, "SituationBeneficiaireConjoint")).Contains("VEU") ? 1 : 0; // VEUF, VEUVE, VEUF(VE)

        /// <summary>Code motif normalisé (majuscules, sans accents, espaces -> _) et contrôlé contre la liste WAFA.</summary>
        private static string? Motif(JsonElement p, string champ, string[] autorises)
        {
            var v = Normaliser(Texte(p, champ)).Replace(' ', '_').Replace('-', '_');
            if (v.Length == 0) return null;
            if (!autorises.Contains(v))
                throw new WafaConversionException($"{champ} '{v}' non accepté par WAFA. Valeurs attendues : {string.Join(", ", autorises)}.");
            return v;
        }

        private static string? Telephone(JsonElement p)
        {
            var v = Texte(p, "GSM");
            return v == null ? null : new string(v.Where(ch => char.IsDigit(ch) || ch == '+').ToArray()) is { Length: > 0 } t ? t : null;
        }

        private static string? Rib(JsonElement p)
        {
            var v = Texte(p, "RIB");
            return v == null ? null : new string(v.Where(char.IsLetterOrDigit).ToArray()) is { Length: > 0 } r ? r : null;
        }

        // ---------------------------------------------------------------- Lecture du payload

        private static string? Texte(JsonElement p, string nom)
        {
            if (!p.TryGetProperty(nom, out var v)) return null;
            var s = v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.GetRawText(),
                JsonValueKind.True => "1",
                JsonValueKind.False => "0",
                _ => null
            };
            return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        }

        private static int? Indicateur(JsonElement p, string nom)
        {
            var v = Normaliser(Texte(p, nom));
            if (v.Length == 0) return null;
            return v is "1" or "TRUE" or "OUI" or "O" or "VRAI" ? 1 : 0;
        }

        private static readonly string[] FormatsDate =
        {
            "yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ssK", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
            "dd/MM/yyyy", "dd/MM/yyyy HH:mm:ss", "d/M/yyyy"
        };

        private static DateTime? LireDate(JsonElement p, string nom)
        {
            var s = Texte(p, nom);
            if (s == null) return null;
            if (DateTime.TryParseExact(s, FormatsDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d.Date;
            // Format SQL Server texte, ex. "Sep 9 1995 12:00AM" (déjà géré côté ONCF).
            if (DateTime.TryParseExact(s, new[] { "MMM d yyyy h:mmtt", "MMM dd yyyy hh:mmtt" }, new CultureInfo("en-US"), DateTimeStyles.AllowWhiteSpaces, out d)) return d.Date;
            if (DateTime.TryParse(s, new CultureInfo("fr-FR"), DateTimeStyles.None, out d)) return d.Date;
            throw new WafaConversionException($"Date invalide pour {nom} : '{s}'.");
        }

        private static string? DateWafa(JsonElement p, string nom) => LireDate(p, nom)?.ToString(FormatDateWafa);

        private static string Aujourdhui() => DateTime.Today.ToString(FormatDateWafa);

        private static string Normaliser(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var decompose = s.Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decompose.Length);
            foreach (var ch in decompose)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>Accumule les champs obligatoires manquants pour les signaler tous en une fois.</summary>
        private sealed class Contexte
        {
            private readonly List<string> _manquants = new();
            public Contexte(JsonElement payload)
            {
                P = payload;
            }

            public JsonElement P { get; }

            /// <summary>Numéro de la personne concernée (adhérent ou bénéficiaire).</summary>
            public string? RefPersonne => Reference(Texte(P, "NumeroAdherent"));
            /// <summary>Numéro de l'adhérent principal, pour un bénéficiaire.</summary>
            public string? RefParent => Reference(Texte(P, "NumeroAdherentParent"));
            /// <summary>Numéro du conjoint de rattachement, pour un enfant.</summary>
            public string? RefConjoint => Reference(Texte(P, "NumConjointRattachement") ?? Texte(P, "NumAdherentConjoint"));

            // WAFA : les numéros d'adhérent sont envoyés tels quels, "/" compris (contrairement à l'ONCF).
            private static string? Reference(string? valeur) => valeur;

            public string Requis(string champWafa, string? valeur)
            {
                if (string.IsNullOrWhiteSpace(valeur))
                {
                    _manquants.Add(champWafa);
                    return "";
                }
                return valeur;
            }

            public void VerifierChampsRequis()
            {
                if (_manquants.Count > 0)
                    throw new WafaConversionException($"Champs obligatoires manquants ou non reconnus : {string.Join(", ", _manquants)}.");
            }
        }
    }
}
