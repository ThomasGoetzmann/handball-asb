namespace HandballAsb.Web.Models;

internal static class TmpViolation
{
    public static Type PageType => typeof(HandballAsb.Web.Pages.NotFound);

    public static int Compute(int a, int b)
    {
        var sum = a + b;
        return sum * 2;
    }
}
