namespace PubnubApi.DocsSnippets.Support;

/// <summary>The keysets the docs snippet tests run against.</summary>
public enum Role
{
    Open,
    Pam,
    DataSync
}

/// <summary>Publish, subscribe and optional secret key of one keyset.</summary>
public sealed record Keys(string PublishKey, string SubscribeKey, string? SecretKey);
