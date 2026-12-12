using System.Reflection;
using SupermarketPos.Infrastructure.Commercial;

namespace SupermarketPos.Wpf.Common;
public static class PublisherConfiguration
{
    public static PublisherOptions Read()
    {
        var metadata = typeof(App).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(a => a.Key, a => a.Value ?? "");
        string Value(string key) => metadata.GetValueOrDefault(key, "");
        var commercial = bool.TryParse(Value("CommercialBuild"),out var enabled)&&enabled;
        var channel = Value("ReleaseChannel");
        var publicKey = (!commercial ? Environment.GetEnvironmentVariable("POS_DEV_PUBLIC_KEY") ?? Value("PublisherPublicKey") : Value("PublisherPublicKey")).Replace("\\n", "\n");
        if (publicKey.Length > 0 && !publicKey.TrimStart().StartsWith('{')&&!publicKey.Contains("BEGIN PUBLIC KEY")) publicKey = "-----BEGIN PUBLIC KEY-----\n" + publicKey + "\n-----END PUBLIC KEY-----";
        if(typeof(App).Assembly.GetManifestResourceStream("SupermarketPos.LicensePublicKeys") is{} resource)
        {
            using var reader=new System.IO.StreamReader(resource);var bundle=reader.ReadToEnd();
            var keys=System.Text.Json.JsonSerializer.Deserialize<Dictionary<string,string>>(bundle)??new();
            if(publicKey.Length==0)publicKey=bundle;
            else if(commercial&&keys.Count>0)
            {
                using var configured=System.Security.Cryptography.ECDsa.Create();configured.ImportFromPem(publicKey);
                var expected=configured.ExportSubjectPublicKeyInfo();
                if(!keys.Values.Any(pem=>{using var trusted=System.Security.Cryptography.ECDsa.Create();trusted.ImportFromPem(pem);return expected.SequenceEqual(trusted.ExportSubjectPublicKeyInfo());}))throw new CommercialException("License_Invalid");
                publicKey=bundle;
            }
        }
        var api=Value("PublisherApi");if(api.Length==0)api="https://high4tech-pos-license-api.high4tech360.workers.dev";
        return new(!commercial ? Environment.GetEnvironmentVariable("POS_DEV_API") ?? api : api,
            publicKey, commercial,
            channel is "development" or "testing" or "stable" ? channel : commercial ? "stable" : "development",Major:typeof(App).Assembly.GetName().Version?.Major??1, Support: Value("PublisherSupport"),
            PublishedAt: DateTimeOffset.TryParse(Value("ReleasePublishedAt"), out var published) ? published : null);
    }
}
