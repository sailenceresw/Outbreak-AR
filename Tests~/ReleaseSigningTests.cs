// The Play Store bundle is only worth making when it will be signed with the owner's key.
public static class ReleaseSigningTests
{
    static string Problem(bool own = true, string store = "me.keystore", string storePass = "a", string alias = "key", string aliasPass = "b") =>
        ReleaseSigning.Problem(own, store, storePass, alias, aliasPass);

    public static void TestAFullySignedBundleIsFine() => Assert.True(Problem() == null, "got " + Problem());

    public static void TestUnitysDebugKeyIsRefused()
    {
        Assert.True(Problem(own: false) != null, "a path left over from before doesn't count");
        Assert.True(Problem(store: "") != null, "no keystore");
    }

    public static void TestForgottenPasswordsAreNoticed()
    {
        Assert.True(Problem(storePass: "") != null, "keystore password");
        Assert.True(Problem(aliasPass: null) != null, "key password");
        Assert.True(Problem(alias: "") != null, "no key chosen");
    }
}
