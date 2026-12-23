using Microsoft.Xna.Framework;

namespace OpenSandbox2D.Ui.Business;

/// <summary>Fixed positions of the owner's office software, in virtual (480×270) pixels.</summary>
public static class OwnerLayout
{
    public const int HeaderH = 36;
    public const int FooterY = 250;

    public static readonly Rectangle Logo = new(6, 5, 26, 26);
    public static readonly Rectangle BuzzBar = new(96, 23, 92, 5);
    public static readonly Rectangle SafeBox = new(300, 5, 84, 26);
    public static readonly Rectangle CollectBtn = new(388, 7, 86, 22);

    /// <summary>Left column: the shop camera, today's numbers and the manager.</summary>
    public static readonly Rectangle Cam = new(6, 40, 200, 114);
    public static readonly Rectangle CamInner = new(10, 44, 192, 100);
    public static readonly Rectangle Today = new(6, 157, 200, 20);
    public static readonly Rectangle Manager = new(6, 180, 200, 66);
    public static readonly Rectangle ManagerFace = new(10, 184, 40, 40);
    public static readonly Rectangle MessageBtn = new(54, 224, 148, 18);

    /// <summary>Right column: tabs and their page.</summary>
    public static readonly Rectangle[] Tabs =
    {
        new(212, 40, 84, 16),
        new(298, 40, 84, 16),
        new(384, 40, 90, 16)
    };

    public static readonly Rectangle Page = new(212, 56, 262, 190);

    public static Rectangle JobCard(int i) => new(Page.X + 4, Page.Y + 4 + i * 61, Page.Width - 8, 57);
    public static Rectangle JobButton(int i) { var c = JobCard(i); return new Rectangle(c.Right - 80, c.Bottom - 22, 74, 17); }
    public static Rectangle JobDrop(int i) { var c = JobCard(i); return new Rectangle(c.Right - 124, c.Bottom - 22, 40, 17); }

    public static Rectangle ProjectCard(int i) => new(Page.X + 4, Page.Y + 4 + i * 61, Page.Width - 8, 57);
    public static Rectangle ProjectButton(int i) { var c = ProjectCard(i); return new Rectangle(c.Right - 80, c.Bottom - 22, 74, 17); }

    public static readonly Rectangle VisitorsBtn = new(Page.Right - 108, Page.Bottom - 22, 104, 17);

    /// <summary>Footer: company chips on the left, Exchange / Desktop / Log off on the right.</summary>
    public static Rectangle Chip(int i) => new(6 + i * 46, FooterY + 3, 44, 15);
    public static readonly Rectangle ExchangeBtn = new(306, FooterY + 3, 56, 15);
    public static readonly Rectangle DesktopBtn = new(366, FooterY + 3, 52, 15);
    public static readonly Rectangle LogOffBtn = new(422, FooterY + 3, 52, 15);

    /// <summary>The manager's message, over everything.</summary>
    public static readonly Rectangle MessageCard = new(80, 34, 320, 200);
    public static Rectangle MessageChoice(int i) => new(MessageCard.X + 12, MessageCard.Y + 112 + i * 24, MessageCard.Width - 24, 21);
    public static readonly Rectangle MessageLater = new(MessageCard.Right - 60, MessageCard.Y + 6, 52, 14);

    /// <summary>When the player owns nothing: the cheapest companies to take over.</summary>
    public static Rectangle TargetRow(int i) => new(60, 84 + i * 30, 360, 26);
    public static Rectangle TargetButton(int i) { var r = TargetRow(i); return new Rectangle(r.Right - 88, r.Y + 5, 82, 16); }
}
