// Whether a Play Store bundle would be signed with the owner's own key. Play turns away a bundle signed with Unity's
// debug key, but only after the upload, so the build asks first. No Unity types, so the logic tests can run it.
public static class ReleaseSigning
{
    // null when everything is there, otherwise what to do about it
    public static string Problem(bool ownKeystore, string keystore, string keystorePassword, string alias, string aliasPassword)
    {
        if (!ownKeystore || string.IsNullOrEmpty(keystore))
            return "No keystore. Make one in Project Settings > Player > Publishing Settings > Keystore Manager and keep a copy somewhere safe.";
        if (string.IsNullOrEmpty(alias)) return "No key chosen. Pick one under Project Key in Publishing Settings.";
        if (string.IsNullOrEmpty(keystorePassword) || string.IsNullOrEmpty(aliasPassword))
            return "The keystore passwords are empty. Unity forgets them every time it closes, so type them again in Publishing Settings.";
        return null;
    }
}
