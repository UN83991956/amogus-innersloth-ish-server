using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static InnerNetServer;

public class RoleBehaviour
{
    public RoleBehaviour(PlayerControl playerControl)
    {
        Player = playerControl;
    }
    public virtual void SetCooldown(float cooldown)
    {
    }
    public PlayerControl Player;
}
public class GuardianAngelRole : RoleBehaviour
{
    public GuardianAngelRole(PlayerControl playerControl) : base(playerControl)
    {
    }
    public override void SetCooldown(float cooldown)
    {
        Player.cooldowns.Protect = true;
        DelayedTask.Do(cooldown / 1.1f, () => Player.cooldowns.Protect = false);
    }
}
public class PhantomRole : RoleBehaviour
{
    public PhantomRole(PlayerControl playerControl) : base(playerControl)
    {
    }
    public override void SetCooldown(float cooldown)
    {
        Player.cooldowns.Vanish = true;
        DelayedTask.Do(cooldown / 1.1f, () => Player.cooldowns.Vanish = false);
    }
    public bool IsInvisible = false;
}
public class JudgeRole : RoleBehaviour
{
    public JudgeRole(PlayerControl playerControl) : base(playerControl)
    {
    }
    public override void SetCooldown(float cooldown)
    {
    }
    public ushort OverruleNonce = 0;
}