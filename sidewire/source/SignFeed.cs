using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
class SignFeed {
    const string KeyName="Kixha.Sidewire.Update.v1";
    static void Main(string[] args){
        bool init=args.Length==1 && args[0]=="--init";
        if(!CngKey.Exists(KeyName)){
            if(!init||File.Exists("UpdatePublic.xml"))throw new Exception("The original publisher key is required.");
            var p=new CngKeyCreationParameters {ExportPolicy=CngExportPolicies.None,KeyUsage=CngKeyUsages.Signing};
            p.Parameters.Add(new CngProperty("Length",BitConverter.GetBytes(3072),CngPropertyOptions.None));
            using(CngKey.Create(CngAlgorithm.Rsa,KeyName,p)){}
        }
        using(var key=CngKey.Open(KeyName))
        using(var rsa=new RSACng(key)){
            if(init&&!File.Exists("UpdatePublic.xml"))File.WriteAllText("UpdatePublic.xml",rsa.ToXmlString(false));
            if(File.ReadAllText("UpdatePublic.xml").Trim()!=rsa.ToXmlString(false))throw new Exception("Unexpected signing key.");
            if(init)return;
            var version=Version.Parse(args[0]).ToString(3);
            byte[] bytes=File.ReadAllBytes(args[1]);
            string sha256;
            using(var h=SHA256.Create())sha256=BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","");
            var kind=args.Length==4 && args[3]=="portable"?"Portable":"MSI";
            var message=Encoding.ASCII.GetBytes("Sidewire-"+kind+"-v1\n"+version+"\n"+sha256);
            var signature=Convert.ToBase64String(rsa.SignData(message,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
            File.WriteAllText(args[2],new JavaScriptSerializer().Serialize(new{version,sha256,signature})+"\n");
        }
    }
}
