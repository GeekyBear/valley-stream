using StardewModdingAPI.Utilities;

namespace ValleyStream.Config;

/// <summary>The options the streamer can edit.</summary>
internal sealed class ModConfig
{
    public ViewerMailConfig ViewerMail { get; set; } = new();
    public ChatPollsConfig ChatPolls { get; set; } = new();
    public AnimalNamingConfig AnimalNaming { get; set; } = new();
    public ChatGiftsConfig ChatGifts { get; set; } = new();
    public ChatModeConfig ChatMode { get; set; } = new();

    /// <summary>The words or phrases which make viewer text wait for the streamer's approval.</summary>
    public List<string> BlockedWords { get; set; } = new()
    {
        "bitch", "cunt", "faggot", "fuck", "fucking", "nigga", "nigger", "retard", "shit", "whore",
        "coño", "maricon", "mierda", "pelotudo", "pendejo", "polla", "puta", "puto", "sudaca", "verga"
    };

    /// <summary>Replace all the options.</summary>
    public void CopyFrom(ModConfig other)
    {
        this.ViewerMail = other.ViewerMail;
        this.ChatPolls = other.ChatPolls;
        this.AnimalNaming = other.AnimalNaming;
        this.ChatGifts = other.ChatGifts;
        this.ChatMode = other.ChatMode;
        this.BlockedWords = other.BlockedWords;
    }

    /// <summary>Fix missing or invalid values, which may happen if the file was edited by hand.</summary>
    public void Normalize()
    {
        this.ViewerMail ??= new();
        this.ViewerMail.RewardName ??= "";
        this.ViewerMail.GiftChance = Math.Clamp(this.ViewerMail.GiftChance, 0, 100);
        this.ViewerMail.GiftItemIds ??= new();

        this.ChatPolls ??= new();
        this.ChatPolls.MenuKey ??= new();
        this.ChatPolls.ResultSeconds = Math.Clamp(this.ChatPolls.ResultSeconds, 1, 600);

        this.AnimalNaming ??= new();
        this.AnimalNaming.RewardName ??= "";

        this.ChatGifts ??= new();
        this.ChatGifts.RewardName ??= "";
        this.ChatGifts.MinBits = Math.Max(1, this.ChatGifts.MinBits);
        this.ChatGifts.ItemIds ??= new();

        this.ChatMode ??= new();
        this.ChatMode.UserCooldownSeconds = Math.Max(0, this.ChatMode.UserCooldownSeconds);
        this.ChatMode.GlobalCooldownSeconds = Math.Max(0, this.ChatMode.GlobalCooldownSeconds);
        this.ChatMode.LetterCommands ??= new();
        this.ChatMode.NameCommands ??= new();
        this.ChatMode.GiftCommands ??= new();

        this.BlockedWords ??= new();
    }
}

/// <summary>The options for viewer letters.</summary>
internal sealed class ViewerMailConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>The name of the Twitch channel point reward which sends a letter.</summary>
    public string RewardName { get; set; } = "Send a letter";

    /// <summary>Whether every letter must be approved by the streamer.</summary>
    public bool RequireApproval { get; set; }

    /// <summary>The percentage of letters that include a gift, from 0 to 100.</summary>
    public int GiftChance { get; set; } = 50;

    /// <summary>The items that can be sent as a gift.</summary>
    public List<string> GiftItemIds { get; set; } = new()
    {
        "(O)18",  // daffodil
        "(O)216", // bread
        "(O)223", // cookie
        "(O)395", // coffee
        "(O)472", // parsnip seeds
        "(O)591", // tulip
        "(O)597"  // blue jazz
    };
}

/// <summary>The options for chat polls.</summary>
internal sealed class ChatPollsConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>The key which opens the menu to start or end a poll.</summary>
    public KeybindList MenuKey { get; set; } = KeybindList.Parse("F8");

    /// <summary>How long to show the result.</summary>
    public int ResultSeconds { get; set; } = 15;
}

/// <summary>The options for naming animals after viewers.</summary>
internal sealed class AnimalNamingConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>The name of the Twitch channel point reward which names an animal.</summary>
    public string RewardName { get; set; } = "Name an animal";

    /// <summary>Whether every name must be approved by the streamer.</summary>
    public bool RequireApproval { get; set; }
}

/// <summary>The options for gifts from the chat.</summary>
internal sealed class ChatGiftsConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>The name of the Twitch channel point reward which sends a gift.</summary>
    public string RewardName { get; set; } = "Send a gift";

    /// <summary>The minimum bits in a single cheer to send a gift.</summary>
    public int MinBits { get; set; } = 100;

    /// <summary>The items that can be sent.</summary>
    public List<string> ItemIds { get; set; } = new()
    {
        "(O)66",  // amethyst
        "(O)211", // pancakes
        "(O)220", // chocolate cake
        "(O)221", // pink cake
        "(O)233", // ice cream
        "(O)400", // strawberry
        "(O)421"  // sunflower
    };
}

/// <summary>The options for chat commands, which let viewers use the features without channel points.</summary>
internal sealed class ChatModeConfig
{
    /// <summary>Whether viewers can use the commands. This is off by default, since they're free.</summary>
    public bool Enabled { get; set; }

    /// <summary>How long each viewer must wait between commands.</summary>
    public int UserCooldownSeconds { get; set; } = 600;

    /// <summary>How long everyone must wait after any command.</summary>
    public int GlobalCooldownSeconds { get; set; } = 30;

    /// <summary>The commands which send a letter, without the <c>!</c>.</summary>
    public List<string> LetterCommands { get; set; } = new() { "carta", "letter" };

    /// <summary>The commands which name an animal, without the <c>!</c>.</summary>
    public List<string> NameCommands { get; set; } = new() { "nombre", "name" };

    /// <summary>The commands which send a gift, without the <c>!</c>.</summary>
    public List<string> GiftCommands { get; set; } = new() { "regalo", "gift" };
}
