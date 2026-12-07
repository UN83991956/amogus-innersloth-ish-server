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
        new Timer((_) => Player.cooldowns.Protect = false, null, (int)(cooldown / 1.1f) * 1000, -1);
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
        new Timer((_) => Player.cooldowns.Vanish = false, null, (int)(cooldown / 1.1f) * 1000, -1);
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