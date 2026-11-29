using FFXIVSubmarineLedger.Application.Records;

namespace FFXIVSubmarineLedger.Domain.Tests.Records;

/// <summary>
/// 收艇时「要不要按名字新建一艘艇」的判定。建错一次的代价是角色底下多出改不掉、删不掉的艇。
/// </summary>
public sealed class SubmarineRegistrationTests
{
    [Fact]
    public void CreatesTheFirstSubmarineOfACharacter()
    {
        Assert.True(SubmarineRegistration.ShouldCreate([]));
    }

    [Fact]
    public void DoesNotCreateASecondSetOfSubmarines()
    {
        // 已经有艇但名字对不上：玩家自己登记的名字和游戏里的默认名各一套，就是这么长出 8 艘的。
        Assert.False(SubmarineRegistration.ShouldCreate(["Blackberry", "Blueberry"]));
    }
}
