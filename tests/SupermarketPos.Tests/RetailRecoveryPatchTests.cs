using Microsoft.EntityFrameworkCore;
using SupermarketPos.Application.Services;
using SupermarketPos.Domain.Business;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Domain.Pricing;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Infrastructure.Persistence;
using SupermarketPos.Infrastructure.Scanning;

namespace SupermarketPos.Tests;

public sealed class RetailRecoveryPatchTests
{
    [Fact]
    public void SamePhoneCannotStackButDifferentPhonesOfSameModelCanPair()
    {
        var store=new MemoryStore();var session=new ScannerSession(store:store);var id=Guid.NewGuid();
        var first=session.PairTrusted(session.CreatePairing().Code,"Same model",id)!;
        var pairing=session.CreatePairing();
        Assert.Throws<ScannerAlreadyPairedException>(()=>session.PairTrusted(pairing.Code,"New display name",id));
        Assert.Single(session.Devices);Assert.Equal(1,session.DuplicatePairings);
        Assert.NotNull(session.Renew(first.RefreshToken,id));
        Assert.NotNull(session.PairTrusted(pairing.Code,"Same model",Guid.NewGuid()));
        Assert.Equal(2,session.Devices.Count);
        var restarted=new ScannerSession(store:store);
        Assert.Throws<ScannerAlreadyPairedException>(()=>restarted.PairTrusted(restarted.CreatePairing().Code,"Same model",id));
        Assert.Equal(2,restarted.Devices.Count);
    }

    [Fact]
    public void ExistingCredentialBindsLegacyPhoneWithoutAddingAnotherRecord()
    {
        var session=new ScannerSession();var first=session.PairTrusted(session.CreatePairing().Code,"Legacy phone")!;
        var id=Guid.NewGuid();
        Assert.Throws<ScannerAlreadyPairedException>(()=>session.PairTrusted(session.CreatePairing().Code,"Legacy phone",id,first.RefreshToken));
        Assert.Single(session.Devices);Assert.NotNull(session.Renew(first.RefreshToken,id));
        Assert.Throws<ScannerAlreadyPairedException>(()=>session.PairTrusted(session.CreatePairing().Code,"Legacy phone",id));
    }

    [Fact]
    public async Task QuestionRecoveryHashesAnswerPersistsLockAndPreservesCodeFallback()
    {
        using var db=new TestDb();db.Context.Settings.Add(new AppSettings("Shop","","en",5,[0m]));await db.Context.SaveChangesAsync();
        var hash=new BCryptPasswordHasher();var auth=new AuthService(new UserRepository(db.Context),hash);
        var setup=new BusinessSetup(db.Context,new UnitOfWork(db.Context),auth,hash);
        var code=await setup.CompleteAsync(new(){StoreName="Shop"},"owner","OriginalPassword123!",
            recoveryQuestion:"What private phrase did I choose?",recoveryAnswer:"  Quiet River  ");
        Assert.Equal("What private phrase did I choose?",await setup.RecoveryQuestionAsync("owner"));
        var row=await db.Context.BusinessConfigurations.SingleAsync();Assert.NotEqual("QUIET RIVER",row.RecoveryAnswerHash);
        await setup.RecoverWithAnswerAsync("owner","quiet river","ReplacementPassword123!");
        await auth.LoginAsync("owner","ReplacementPassword123!");auth.Logout();
        for(var i=0;i<5;i++)Assert.Equal("Setup_RecoveryInvalid",(await Assert.ThrowsAsync<BusinessValidationException>(()=>setup.RecoverWithAnswerAsync("owner","wrong answer","AnotherPassword123!"))).Message);
        using(var reopened=db.NewContext())
        {
            var service=new BusinessSetup(reopened,new UnitOfWork(reopened),auth,hash);
            Assert.Equal("Setup_RecoveryLocked",(await Assert.ThrowsAsync<BusinessValidationException>(()=>service.RecoverWithAnswerAsync("owner","quiet river","AnotherPassword123!"))).Message);
        }
        row.RecoveryLockedUntil=DateTime.UtcNow.AddMinutes(-1);await db.Context.SaveChangesAsync();
        await setup.RecoverAsync("owner",code!,"CodeFallbackPassword123!");await auth.LoginAsync("owner","CodeFallbackPassword123!");
        await Assert.ThrowsAsync<BusinessValidationException>(()=>setup.SetRecoveryQuestionAsync("wrong","What private phrase now?","New secret"));
        await setup.SetRecoveryQuestionAsync("CodeFallbackPassword123!","What private phrase now?","New secret");
        auth.Logout();await setup.RecoverWithAnswerAsync("owner","NEW SECRET","FinalPassword123!");
        Assert.DoesNotContain(await db.Context.BusinessAudits.Select(a=>a.Summary).ToArrayAsync(),s=>s.Contains("SECRET",StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task LongProductBarcodesRoundTripWithoutTruncationAndStillEnforceLimit()
    {
        using var db=new TestDb();var category=new Category("Hardware");db.Context.Categories.Add(category);await db.Context.SaveChangesAsync();
        var code=new string('A',512);var product=new Product(code,"Hardware",10m,0m,Unit.Piece,0m,category.Id);
        db.Context.Products.Add(product);await db.Context.SaveChangesAsync();
        using var reopened=db.NewContext();Assert.Equal(code,(await reopened.Products.SingleAsync()).Barcode);
        Assert.Throws<DomainException>(()=>product.SetBarcode(code+"A"));
        Assert.Throws<DomainException>(()=>product.SetBarcode("POSLOC:12"));
        Assert.Equal(512,db.Context.Model.FindEntityType(typeof(Product))!.FindProperty(nameof(Product.Barcode))!.GetMaxLength());
    }

    private sealed class MemoryStore:IScannerTrustStore
    {
        private IReadOnlyList<ScannerTrust> rows=[];
        public IReadOnlyList<ScannerTrust> LoadAll()=>rows;
        public void SaveAll(IReadOnlyList<ScannerTrust> trusted)=>rows=trusted.ToArray();
    }
}

