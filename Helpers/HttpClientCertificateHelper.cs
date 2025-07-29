using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;

namespace AdherentSyncApp.Helpers
{
    public static class HttpClientCertificateHelper
    {


        public static HttpClientHandler CreateHttpHandlerWithCertificate(IConfiguration configuration)
        {
            // Forcer TLS 1.2 ou plus
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls13;

            var handler = new HttpClientHandler();
            handler.SslProtocols = System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13;

            // Charger certificat client

            var certPath = configuration["CertificateSettings:Path"];
            var certPassword = configuration["CertificateSettings:Password"];

            var clientCert = new X509Certificate2(certPath, certPassword,
                X509KeyStorageFlags.MachineKeySet |
                X509KeyStorageFlags.PersistKeySet |
                X509KeyStorageFlags.Exportable);

            handler.ClientCertificates.Add(clientCert);

            // Ne vérifie pas les erreurs SSL (à activer UNIQUEMENT en dev !)
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;

            // 🟢 Alternative plus fine : ignorer certains types d'erreurs seulement
            /*
            handler.ServerCertificateCustomValidationCallback = (request, cert, chain, errors) =>
            {
                if (errors == SslPolicyErrors.None)
                    return true;

                // Autoriser uniquement les erreurs de nom de certificat
                if ((errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0)
                    return true;

                return false;
            };
            */

            return handler;
        }


        //public static HttpClientHandler CreateHttpHandlerWithCertificate(IConfiguration configuration)
        //{
        //    var certPath = configuration["CertificateSettings:Path"];
        //    var certPassword = configuration["CertificateSettings:Password"];

        //    if (string.IsNullOrEmpty(certPath) || string.IsNullOrEmpty(certPassword))
        //        throw new InvalidOperationException("Les paramètres du certificat client sont manquants dans la configuration.");

        //    if (!System.IO.File.Exists(certPath))
        //        throw new InvalidOperationException($"Certificat non trouvé à l'emplacement : {certPath}");

        //    var cert = new X509Certificate2(certPath, certPassword,
        //        X509KeyStorageFlags.MachineKeySet |
        //        X509KeyStorageFlags.PersistKeySet |
        //        X509KeyStorageFlags.Exportable);

        //    // 🔐 Force TLS 1.2 pour le handler
        //    var handler = new HttpClientHandler();
        //    handler.SslProtocols = SslProtocols.Tls12;

        //    handler.ClientCertificates.Add(cert);
        //    handler.ClientCertificateOptions = ClientCertificateOption.Manual;

        //    // 🔒 Vérifie certificat serveur (décommenter cette ligne en prod)
        //    //handler.ServerCertificateCustomValidationCallback = (message, cert2, chain, sslPolicyErrors) =>
        //    //{
        //    //  //  return sslPolicyErrors == System.Net.Security.SslPolicyErrors.None;
        //    //};

        //    return handler;
        //}

    }
}
