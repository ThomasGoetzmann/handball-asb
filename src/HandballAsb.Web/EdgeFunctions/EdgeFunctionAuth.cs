namespace HandballAsb.Web.EdgeFunctions;

public enum EdgeFunctionAuth
{
    /// <summary>JWT de l'utilisateur connecté : c'est cette identité qui prouve son autorisation côté Function.</summary>
    Session,

    /// <summary>Clé anonyme, pour les Functions appelées avant toute connexion.</summary>
    Anon,
}
