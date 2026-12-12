using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Infrastructure.Commercial;

namespace SupermarketPos.Tests;

public sealed class CloudLicensingTests
{
    private static SignedEnvelope Sign(LicenseClaims claims,ECDsa key)
    {
        var bytes=JsonSerializer.SerializeToUtf8Bytes(claims,SignedDocuments.Json);
        return new(Convert.ToBase64String(bytes),Convert.ToBase64String(key.SignData(bytes,HashAlgorithmName.SHA256,DSASignatureFormat.IeeeP1363FixedFieldConcatenation)),claims.KeyId);
    }
    private static LicenseClaims Claims(string? nonce=null,string? reference=null)=>new(2,SignedDocuments.Product,"license","assignment","device","main",1,DateTimeOffset.UtcNow.AddYears(-3),DateTimeOffset.UtcNow.AddDays(-1),Modules:["sales","inventory"],Business:"Test shop",DeviceLabel:"Counter 1",Challenge:nonce,LicenseReference:reference,KeyId:"key-one");
    private static string Root()=>Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"pos-license-"+Guid.NewGuid().ToString("N"))).FullName;
    private static PublisherOptions Options(ECDsa key)=>new("https://unavailable.invalid",JsonSerializer.Serialize(new Dictionary<string,string>{{"key-one",key.ExportSubjectPublicKeyInfoPem()}}),true,PublishedAt:DateTimeOffset.UtcNow);
    [Fact]
    public void OfflineChallengeIsConsumedAndPerpetualOwnershipSurvivesUpdateExpiryAndRestart()
    {
        var root=Root();try
        {
            using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var store=new ProtectedLocalStore(root);var client=new LicenseClient(Options(key),store,"device");
            var activationKey="POS-"+new string('a',48);using var request=JsonDocument.Parse(client.OfflineRequest(activationKey,"Counter 1"));
            Assert.Equal(2,request.RootElement.GetProperty("schema").GetInt32());var nonce=request.RootElement.GetProperty("nonce").GetString();Assert.Matches("^[a-f0-9]{64}$",nonce!);
            var reference=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(activationKey))).ToLowerInvariant();
            var envelope=Sign(Claims(nonce,reference),key);var json=JsonSerializer.Serialize(envelope,SignedDocuments.Json);client.Import(json);
            Assert.Null(store.Read("activation-request"));Assert.Equal("perpetual",client.Current!.Kind);Assert.True(client.Allows("sales"));Assert.False(client.Allows("purchases"));
            client.Import(JsonSerializer.Serialize(envelope,new JsonSerializerOptions(SignedDocuments.Json){WriteIndented=true}));
            var restarted=new LicenseClient(Options(key),store,"device");Assert.Equal("license",restarted.Current!.LicenseId);Assert.True(restarted.Current.UpdatesUntil<DateTimeOffset.UtcNow);
            Assert.Throws<CommercialException>(()=>new LicenseClient(Options(key),store,"copied-device").Current);
            Assert.DoesNotContain(activationKey,File.ReadAllText(Path.Combine(root,"activation.protected")));
        }finally{Directory.Delete(root,true);}
    }
    [Theory]
    [InlineData("challenge")][InlineData("reference")][InlineData("device")][InlineData("product")][InlineData("module")][InlineData("key")][InlineData("version")]
    public void OfflineImportRejectsMismatchedOrInvalidClaimsWithoutReplacingTheCertificate(string change)
    {
        var root=Root();try
        {
            using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var store=new ProtectedLocalStore(root);var client=new LicenseClient(Options(key),store,"device");
            var activationKey="POS-"+new string('b',48);using var request=JsonDocument.Parse(client.OfflineRequest(activationKey,"Counter 1"));
            var nonce=request.RootElement.GetProperty("nonce").GetString();var reference=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(activationKey))).ToLowerInvariant();
            var claims=Claims(nonce,reference);claims=change switch
            {
                "challenge"=>claims with{Challenge=new string('0',64)},"reference"=>claims with{LicenseReference=new string('0',64)},
                "device"=>claims with{Device="another"},"product"=>claims with{Product="another"},"module"=>claims with{Modules=["unknown"]},
                "key"=>claims with{KeyId="unknown"},_=>claims with{Schema=9}
            };
            Assert.Throws<CommercialException>(()=>client.Import(JsonSerializer.Serialize(Sign(claims,key),SignedDocuments.Json)));Assert.Null(client.Current);Assert.Null(store.Read("activation"));
        }finally{Directory.Delete(root,true);}
    }
    [Fact]
    public void NewOfflineRequestInvalidatesThePreviousChallenge()
    {
        var root=Root();try
        {
            using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var client=new LicenseClient(Options(key),new(root),"device");var activationKey="POS-"+new string('c',48);
            using var first=JsonDocument.Parse(client.OfflineRequest(activationKey,"Counter 1"));var reference=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(activationKey))).ToLowerInvariant();
            var stale=Sign(Claims(first.RootElement.GetProperty("nonce").GetString(),reference),key);client.OfflineRequest(activationKey,"Counter 1");
            Assert.Throws<CommercialException>(()=>client.Import(JsonSerializer.Serialize(stale,SignedDocuments.Json)));
        }finally{Directory.Delete(root,true);}
    }
    [Fact]
    public void PublicKeyRotationRetainsHistoricalSignaturesAndRejectsTampering()
    {
        using var first=ECDsa.Create(ECCurve.NamedCurves.nistP256);using var second=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var keys=JsonSerializer.Serialize(new Dictionary<string,string>{{"key-one",first.ExportSubjectPublicKeyInfoPem()},{"key-two",second.ExportSubjectPublicKeyInfoPem()}});
        var old=Sign(Claims(),first);Assert.Equal("license",SignedDocuments.License(old,keys,"device",1).LicenseId);
        var next=Sign(Claims() with{KeyId="key-two"},second);Assert.Equal("key-two",SignedDocuments.License(next,keys,"device",1).KeyId);
        Assert.Throws<CommercialException>(()=>SignedDocuments.License(old with{KeyId="key-two"},keys,"device",1));
        Assert.Throws<CommercialException>(()=>SignedDocuments.License(old with{Payload=Convert.ToBase64String("{}"u8.ToArray())},keys,"device",1));
    }
    [Fact]
    public void BackdatedClockCannotLockOutPerpetualOwnership()
    {
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var options=Options(key);
        var afterLocalClock=Claims() with {IssuedAt=DateTimeOffset.UtcNow.AddDays(7)};
        Assert.Equal("perpetual",SignedDocuments.License(Sign(afterLocalClock,key),options.PublicKeyPem,"device",1).Kind);
        var trial=afterLocalClock with {Kind="trial",ExpiresAt=afterLocalClock.IssuedAt.AddDays(7)};
        Assert.Throws<CommercialException>(()=>SignedDocuments.License(Sign(trial,key),options.PublicKeyPem,"device",1));
    }
    [Fact]
    public void TrialExpirationIsSeparateAndPerpetualDocumentsCannotCarryAnExpiry()
    {
        using var key=ECDsa.Create(ECCurve.NamedCurves.nistP256);var options=Options(key);
        Assert.Throws<CommercialException>(()=>SignedDocuments.License(Sign(Claims() with{Kind="trial",ExpiresAt=DateTimeOffset.UtcNow.AddMinutes(-1)},key),options.PublicKeyPem,"device",1));
        Assert.Throws<CommercialException>(()=>SignedDocuments.License(Sign(Claims() with{ExpiresAt=DateTimeOffset.UtcNow.AddYears(1)},key),options.PublicKeyPem,"device",1));
        Assert.Equal("trial",SignedDocuments.License(Sign(Claims() with{Kind="trial",ExpiresAt=DateTimeOffset.UtcNow.AddDays(1)},key),options.PublicKeyPem,"device",1).Kind);
    }
    [Fact]
    public async Task ModuleDenialPreservesExistingDataAndCannotBeBypassedWithDirectRepositoryWrites()
    {
        using var test=new TestDb();var db=test.Context;var category=new Category("Existing category");db.Categories.Add(category);await db.SaveChangesAsync();
        var product=new Product("LICENSE-TEST","Existing item",50,0,Unit.Piece,3,category.Id);db.Products.Add(product);await db.SaveChangesAsync();
        db.ModulePermission=module=>module!="inventory";product.SetPrice(75);
        await Assert.ThrowsAsync<CommercialException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
        Assert.Equal(50,(await db.Products.SingleAsync()).UnitPrice);Assert.Equal(3,(await db.Products.SingleAsync()).StockQuantity);
        Assert.Throws<CommercialException>(()=>db.AuthorizeModuleWrite("inventory"));
        db.WritePermission=()=>false;Assert.Throws<CommercialException>(()=>db.AuthorizeModuleWrite("pharmacy"));
    }
    [Theory]
    [InlineData("tech-retail")][InlineData("pharmacy")][InlineData("warehousing")]
    public async Task ProductFeatureWritesAlsoRequireTheirFeatureEntitlement(string denied)
    {
        using var test=new TestDb();var db=test.Context;var category=new Category("Existing");var location=new StockLocation("Rack");db.AddRange(category,location);await db.SaveChangesAsync();
        var product=new Product("FEATURE-TEST","Existing item",50,0,Unit.Piece,1,category.Id);db.Products.Add(product);await db.SaveChangesAsync();
        db.ModulePermission=module=>module!=denied;
        if(denied=="tech-retail")product.SetSerialTracking(true,0);else if(denied=="pharmacy")product.SetMedicineDetails("Ingredient","10mg","Tablet","Company");else product.SetDefaultLocation(location.Id);
        await Assert.ThrowsAsync<CommercialException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();var saved=await db.Products.SingleAsync();Assert.False(saved.TrackSerial);Assert.Equal("",saved.MedicineGeneric);Assert.Null(saved.DefaultLocationId);
    }
}
