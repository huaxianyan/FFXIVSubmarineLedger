namespace FFXIVSubmarineLedger.Domain.Characters;

/// <summary>把某艘艇改成这个名字。批量改名时一起提交，中间不会留下撞名字的半步状态。</summary>
public sealed record SubmarineRename(Guid Id, string Name);
