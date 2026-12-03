using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

namespace AdherentSyncApp.Helpers
{
    /// <summary>
    /// Certificat client utilisé pour l'authentification TLS auprès du proxy ONCF.
    ///
    /// Mode recommandé (serveur) : le .pfx est importé une seule fois dans le magasin Windows
    /// (LocalMachine\Personnel) et on le retrouve par son empreinte (CertificateSettings:Thumbprint).
    /// Rien n'est écrit sur le disque au chargement : le compte du pool IIS a seulement besoin
    /// du droit de lecture sur la clé privée.
    ///
    /// Mode de repli (poste de dev) : si aucune empreinte n'est configurée, chargement du fichier
    /// CertificateSettings:Path comme avant, mais une seule fois pour toute la vie de l'application.
    /// </summary>
    public static class OncfCertificat
    {
        public static X509Certificate2 Charger(IConfiguration config, bool isDevelopment)
        {
            var empreinte = config["CertificateSettings:Thumbprint"];
            var cert = string.IsNullOrWhiteSpace(empreinte)
                ? DepuisFichier(config, isDevelopment)
                : DepuisMagasin(empreinte, config["CertificateSettings:StoreLocation"]);

            VerifierClePrivee(cert);
            Serilog.Log.Information(
                "Certificat ONCF chargé ({Source}) : {Sujet}, empreinte {Empreinte}, valide jusqu'au {Fin:dd/MM/yyyy}",
                string.IsNullOrWhiteSpace(empreinte) ? "fichier" : "magasin Windows", cert.Subject, cert.Thumbprint, cert.NotAfter);
            if (cert.NotAfter < DateTime.Now)
                Serilog.Log.Warning("Le certificat ONCF {Empreinte} est EXPIRÉ depuis le {Fin:dd/MM/yyyy}", cert.Thumbprint, cert.NotAfter);
            return cert;
        }

        private static X509Certificate2 DepuisMagasin(string empreinte, string? emplacement)
        {
            // Une empreinte copiée depuis la console MMC contient souvent des espaces ou un caractère invisible en tête.
            var propre = Regex.Replace(empreinte, "[^0-9A-Fa-f]", "").ToUpperInvariant();
            var location = Enum.TryParse<StoreLocation>(emplacement, true, out var l) ? l : StoreLocation.LocalMachine;

            using var store = new X509Store(StoreName.My, location);
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
            var trouves = store.Certificates.Find(X509FindType.FindByThumbprint, propre, validOnly: false);
            if (trouves.Count == 0)
                throw new InvalidOperationException(
                    $"Certificat ONCF introuvable dans {location}\\Personnel pour l'empreinte {propre}. " +
                    "Vérifier l'import du .pfx (certlm.msc) et la valeur de CertificateSettings:Thumbprint.");
            return trouves[0];
        }

        private static X509Certificate2 DepuisFichier(IConfiguration config, bool isDevelopment)
        {
            var flags = isDevelopment
                ? X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet
                : X509KeyStorageFlags.MachineKeySet | X509KeyStorageFlags.PersistKeySet | X509KeyStorageFlags.Exportable;
            return new X509Certificate2(config["CertificateSettings:Path"]!, config["CertificateSettings:Password"], flags);
        }

        /// <summary>Ouvre la clé privée pour échouer tout de suite, avec un message clair, si le compte n'y a pas accès.</summary>
        private static void VerifierClePrivee(X509Certificate2 cert)
        {
            if (!cert.HasPrivateKey)
                throw new InvalidOperationException($"Le certificat ONCF {cert.Thumbprint} n'a pas de clé privée : réimporter le .pfx (et non le .cer).");
            try
            {
                using AsymmetricAlgorithm? cle = (AsymmetricAlgorithm?)cert.GetRSAPrivateKey() ?? cert.GetECDsaPrivateKey();
                if (cle == null) throw new InvalidOperationException("type de clé non pris en charge");
            }
            catch (Exception ex) when (ex is CryptographicException or InvalidOperationException)
            {
                throw new InvalidOperationException(
                    $"Le compte « {Environment.UserDomainName}\\{Environment.UserName} » ne peut pas lire la clé privée du certificat ONCF {cert.Thumbprint}. " +
                    "Dans certlm.msc : clic droit sur le certificat > Toutes les tâches > Gérer les clés privées > ajouter ce compte en Lecture.", ex);
            }
        }
    }
}
