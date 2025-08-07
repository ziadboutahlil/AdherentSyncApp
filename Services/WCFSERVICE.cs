using OncfConnector;
using System.Runtime.Serialization;
using System.ServiceModel;

[ServiceContract(Namespace = "ONCF.FMVIPOSEF")]
public interface IBeneficiaryWcfService
{
    [OperationContract]
    AddBeneficiaryResponse AddBeneficiary(addBeneficiaryRequest request);

    [OperationContract]
    UpdateBeneficiaryResponse UpdateBeneficiary(UpdateBeneficiaryRequest request);

    [OperationContract]
    DeactivateBeneficiaryResponse DeactivateBeneficiary(DeactivateBeneficiaryRequest request);

    [OperationContract]
    ActivateBeneficiaryResponse ActivateBeneficiary(ActivateBeneficiaryRequest request);
}

[DataContract]
public class addBeneficiaryRequest
{
    [DataMember(Name = "head")]
    public RequestHeader Head { get; set; }

    [DataMember(Name = "body")]
    public AddBeneficiaryBody Body { get; set; }
}
[DataContract]
public class AddBeneficiaryBody
{
    [DataMember(Name = "numerobeneficiaire")]
    public string numerobeneficiaire { get; set; }

    [DataMember(Name = "nomfr")]
    public string nomfr { get; set; }

    [DataMember(Name = "prenomfr")]
    public string prenomfr { get; set; }

    [DataMember(Name = "nomar")]
    public string nomar { get; set; }

    [DataMember(Name = "prenomar")]
    public string prenomar { get; set; }

    [DataMember(Name = "civilite")]
    public string civilite { get; set; }

    [DataMember(Name = "dateNaissance")]
    public string dateNaissance { get; set; }

    [DataMember(Name = "numeroidentite")]
    public string numeroidentite { get; set; }

    [DataMember(Name = "typeidentite")]
    public string typeidentite { get; set; }

    [DataMember(Name = "typeadherent")]
    public string typeadherent { get; set; }

    [DataMember(Name = "adresse")]
    public string adresse { get; set; }

    [DataMember(Name = "ville")]
    public string ville { get; set; }

    [DataMember(Name = "email")]
    public string email { get; set; }

    [DataMember(Name = "tel")]
    public string tel { get; set; }

    [DataMember(Name = "numeroBeneficiareParent")]
    public string numeroBeneficiareParent { get; set; }

    [DataMember(Name = "dateDebutValidite")]
    public string dateDebutValidite { get; set; }

    [DataMember(Name = "dateFinValidite")]
    public string dateFinValidite { get; set; }
}
[DataContract]
public class UpdateBeneficiaryBody
{
    [DataMember(Name = "numeroBeneficiaire")]
    public string numeroBeneficiaire { get; set; }

    [DataMember(Name = "nomfr")]
    public string nomfr { get; set; }

    [DataMember(Name = "prenomfr")]
    public string prenomfr { get; set; }

    [DataMember(Name = "nomar")]
    public string nomar { get; set; }

    [DataMember(Name = "prenomar")]
    public string prenomar { get; set; }

    [DataMember(Name = "civilite")]
    public string civilite { get; set; }

    [DataMember(Name = "dateNaissance")]
    public string dateNaissance { get; set; }

    [DataMember(Name = "numeroidentite")]
    public string numeroidentite { get; set; }

    [DataMember(Name = "typeidentite")]
    public string typeidentite { get; set; }

    [DataMember(Name = "typeadherent")]
    public string typeadherent { get; set; }

    [DataMember(Name = "adresse")]
    public string adresse { get; set; }

    [DataMember(Name = "ville")]
    public string ville { get; set; }

    [DataMember(Name = "email")]
    public string email { get; set; }

    [DataMember(Name = "tel")]
    public string tel { get; set; }

    [DataMember(Name = "numeroBeneficiareParent")]
    public string numeroBeneficiareParent { get; set; }

    [DataMember(Name = "dateDebutValidite")]
    public string dateDebutValidite { get; set; }

    [DataMember(Name = "dateFinValidite")]
    public string dateFinValidite { get; set; }
}
[DataContract]
public class UpdateBeneficiaryRequest
{
    [DataMember(Name = "head")]
    public RequestHeader Head { get; set; }

    [DataMember(Name = "body")]
    public UpdateBeneficiaryBody Body { get; set; }
}
[DataContract]
public class DesactivateBeneficiaryBody
{
    [DataMember(Name = "numeroBeneficiaire")]
    public string numeroBeneficiaire { get; set; }
}
[DataContract]
public class DeactivateBeneficiaryRequest
{
    [DataMember(Name = "head")]
    public RequestHeader Head { get; set; }

    [DataMember(Name = "body")]
    public BeneficiaryIdentifier Body { get; set; }
}
[DataContract]
public class ActivateBeneficiaryBody
{
    [DataMember(Name = "numeroBeneficiaire ")]
    public string numeroBeneficiaire { get; set; }


    [DataMember(Name = "datefinvalidite")]
    public string datefinvalidite { get; set; }
}




[DataContract]
public class ActivateBeneficiaryRequest
{
    [DataMember(Name = "head")]
    public RequestHeader Head { get; set; }

    [DataMember(Name = "body")]
    public BeneficiaryIdentifier Body { get; set; }
}

[DataContract]
public class BeneficiaryIdentifier
{
    [DataMember]
    public string NumeroBeneficiaire { get; set; }
}

[DataContract]
public class RequestHeader
{
    [DataMember]
    public string Namespace { get; set; }

    [DataMember]
    public string Version { get; set; }

    [DataMember]
    public int? ReturnedLines { get; set; }
}
#region addBenefeciray
[DataContract]
public class ResponseHeader
{
    [DataMember(Name = "namespace")]
    public string Namespace { get; set; }

    [DataMember(Name = "version")]
    public string Version { get; set; }

    [DataMember(Name = "returnedLines")]
    public int returnedLines { get; set; }

    [DataMember(Name = "errorCode")]
    public int errorCode { get; set; }

    [DataMember(Name = "errorMessage")]
    public string errorMessage { get; set; }
}

[DataContract]
public class AddBeneficiaryResponse
{
    [DataMember(Name = "head")]
    public ResponseHeader head { get; set; }

    [DataMember(Name = "body")]
    public object body { get; set; }
}
[DataContract]
public class AddBeneficiaryResponseWrapper
{
    [DataMember(Name = "AddBeneficiaryResponse")]
    public AddBeneficiaryResponse AddBeneficiaryResponse { get; set; }
}
#endregion
#region updatebeneficiatry
[DataContract]
public class UpdateBeneficiaryResponse
{
    [DataMember(Name = "head")]
    public ResponseHeader head { get; set; }

    [DataMember(Name = "body")]
    public object body { get; set; }
}
[DataContract]
public class UpdateBeneficiaryResponseWrapper
{
    [DataMember(Name = "UpdateBeneficiaryResponse")]
    public UpdateBeneficiaryResponse UpdateBeneficiaryResponse { get; set; }
}
#endregion

[DataContract]
public class DeactivateBeneficiaryResponse
{
    [DataMember(Name = "head")]
    public ResponseHeader head { get; set; }

    [DataMember(Name = "body")]
    public object body { get; set; }
}
[DataContract]
public class DeactivateBeneficiaryResponseWrapper
{
    [DataMember(Name = "DeactivateBeneficiaryResponse")]
    public UpdateBeneficiaryResponse DeactivateBeneficiaryResponse { get; set; }
}
[DataContract]
public class ActivateBeneficiaryResponse
{
    [DataMember(Name = "head")]
    public ResponseHeader head { get; set; }

    [DataMember(Name = "body")]
    public object body { get; set; }
}
[DataContract]
public class ActivateBeneficiaryResponseWrapper
{
    [DataMember(Name = "ActivateBeneficiaryResponse")]
    public ActivateBeneficiaryResponse ActivateBeneficiaryResponse { get; set; }
}
