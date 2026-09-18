using HandballAsb.Web.Members;

namespace HandballAsb.Web.Tests.Members;

/// <summary>
/// Tests unitaires de <c>MembersService.NormalizeForSearch</c> (issue #180 : recherche par nom,
/// insensible à la casse et aux accents, écran Membres) — pure, aucun accès Supabase.
/// </summary>
public class MembersServiceNormalizeForSearchTests
{
    [Fact]
    public void IgnoreLaCasse()
    {
        // Act & Assert
        Assert.Equal(MembersService.NormalizeForSearch("jojo"), MembersService.NormalizeForSearch("JOJO"));
    }

    [Fact]
    public void IgnoreLesAccents()
    {
        // Act & Assert
        Assert.Equal(MembersService.NormalizeForSearch("Élodie"), MembersService.NormalizeForSearch("elodie"));
    }
}
