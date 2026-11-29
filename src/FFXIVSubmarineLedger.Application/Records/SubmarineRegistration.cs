namespace FFXIVSubmarineLedger.Application.Records;

/// <summary>
/// 收艇时要不要按日志里的名字新建一艘艇。
///
/// 只在「这个角色名下一艘艇都没有」时建。以前是名字对不上就建，于是玩家自己登记的名字
/// 和游戏里的默认名（<c>Submarine-1</c> 之类）各存一套，一个角色底下长出 8 艘艇，
/// 而角色页只给 4 个位置，多出来的既改不了也删不掉。
///
/// 已经有艇但名字对不上时，交给用户决定：在确认行里手选已有的那艘，或者去角色页改名。
/// </summary>
public static class SubmarineRegistration
{
    public static bool ShouldCreate(IReadOnlyList<string> ownedNames) => ownedNames.Count == 0;
}
