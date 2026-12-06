using HandballAsb.Web.Notices;
using HandballAsb.Web.Tests.Device;

namespace HandballAsb.Web.Tests.Notices;

/// <summary>Messages ponctuels : un message n'est proposé que tant qu'il n'a pas été lu.</summary>
public class NoticeStoreTests
{
    private static readonly Notice First = new("a", "A", "texte a");
    private static readonly Notice Second = new("b", "B", "texte b");

    [Fact]
    public void AucunMessageLu_ProposeLePremier()
    {
        // Arrange
        var store = new NoticeStore(new InMemoryDeviceStorage());

        // Act
        var next = store.NextUnseen([First, Second]);

        // Assert
        Assert.Equal(First, next);
    }

    [Fact]
    public void MessageLu_NEstPlusProposeEtLeSuivantPrendLaPlace()
    {
        // Arrange
        var storage = new InMemoryDeviceStorage();
        new NoticeStore(storage).MarkSeen(First);

        // Act
        var next = new NoticeStore(storage).NextUnseen([First, Second]);

        // Assert
        Assert.Equal(Second, next);
    }

    [Fact]
    public void TousLesMessagesLus_NeProposeRien()
    {
        // Arrange
        var store = new NoticeStore(new InMemoryDeviceStorage());
        store.MarkSeen(First);
        store.MarkSeen(Second);

        // Act
        var next = store.NextUnseen([First, Second]);

        // Assert
        Assert.Null(next);
    }
}
