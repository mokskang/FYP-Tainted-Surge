using System.Collections.Generic;

/// Every line of the story, in one place - edit the text here.
///
/// A line is "SPEAKER: what they say"; without a speaker it is narration.
/// The lines of a level are looked up by the scene's name.
public static class StoryScript
{
    public const string Guide = "DUDU";
    public const string Hand = "JIM";

    /// Black screen before Level 1 (once each time the game is started).
    public static readonly string[] Opening =
    {
        "The world choked on what people threw away.",
        "The people are gone. Their pollution stayed.",
        "From it, spirits were born - most of them twisted, a few of them kind.",
        "You are one of the kind ones.",
    };

    /// Black screen after JIM falls.
    public static readonly string[] Ending =
    {
        "With the last of his power, JIM does what he once set out to do. It washes over the world.",
        "The air clears. The water runs. The soil breathes.",
        "No one is left to thank you.",
        "The world is clean anyway.",
    };

    /// The levels the ending flies over, in order (scene names). One line of
    /// 'Ending' above is shown over each.
    public static readonly string[] EndingScenes = { "Stage1-City", "Stage2-Sewer", "Stage3-Forest", "Stage4-Source" };

    /// Shown at the very end.
    public const string EndingTitle = "TAINTED SURGE\n\n<size=60%>Thank you for playing</size>";

    /// The credits that roll up the right of the screen during the ending. An empty line leaves a gap.
    public static readonly string[] Credits =
    {
        "<b>TAINTED SURGE</b>",
        "",
        "",
        "<size=80%>GAME DESIGN  -  PROGRAMMING  -  LEVELS</size>",
        "(your name)",
        "",
        "<size=80%>SUPERVISOR</size>",
        "(supervisor's name)",
        "",
        "<size=80%>3D MODELS</size>",
        "Generated with Meshy AI",
        "",
        "<size=80%>VISUAL EFFECTS</size>",
        "Gabriel Aguiar Productions",
        "Kenney Particle Pack",
        "",
        "<size=80%>MUSIC</size>",
        "(track - artist)",
        "",
        "<size=80%>MADE WITH</size>",
        "Unity",
        "",
        "",
        "A Final Year Project",
    };

    public class Level
    {
        /// The guide floats beside the player in this level.
        public bool guide = true;
        /// Said a moment after the level starts.
        public string[] intro;
        /// Said when something happens; see StoryDirector for the keys.
        public Dictionary<string, string[]> events = new Dictionary<string, string[]>();
    }

    private static readonly Dictionary<string, Level> Levels = new Dictionary<string, Level>
    {
        { "Stage1-City", new Level {
            intro = new[]
            {
                "DUDU: You're awake. Good. I'm DUDU - I'll guide you.",
                "DUDU: This city is drowning in pollution. Hold out until the way down opens.",
                "DUDU: Careful what power you take. The fast kind feeds the meters.",
            },
            events =
            {
                { "boss", new[] { "DUDU: A meter is full - the pollution has taken a body. Bring it down!" } },
                { "exit", new[] { "DUDU: The manhole is open. Run for it!" } },
                { "won",  new[] { "DUDU: Well done. What you cleansed, I will keep safe." } },
            } } },

        { "Stage2-Sewer", new Level {
            intro = new[]
            {
                "DUDU: The sewers. Four altars once kept this water clean.",
                "DUDU: Activate them all. Stand close and hold on - they take time.",
            },
            events =
            {
                { "altar_first", new[] { "DUDU: It works. I can feel its power... let me hold on to it." } },
                { "altar_last",  new[] { "DUDU: All four. So much power in one place." } },
                { "won",         new[] { "DUDU: Don't worry about where it goes. Trust me." } },
            } } },

        { "Stage3-Forest", new Level {
            intro = new[]
            {
                "DUDU: The forest is sick. The sources of it are scattered across the river.",
                "DUDU: Destroy every source. I will gather what is purified.",
                "DUDU: When the last one is gone, the altar at the heart of the forest will wake. Activate it.",
            },
            events =
            {
                { "source_first", new[] { "DUDU: Purified. Give it to me - it would only fade here." } },
                { "source_last",  new[] { "DUDU: That was the last one. I have never held this much." } },
                { "won",          new[] { "DUDU: One place left. The place it all came from." } },
            } } },

        { "Stage4-Source", new Level {
            intro = new[]
            {
                "DUDU: This is where the pollution was born.",
                "DUDU: Survive twenty waves. If any meter fills here, it is over.",
                "DUDU: When it falls quiet, there is an altar in the cave to the north.",
            },
            events =
            {
                { "wave_half",  new[] { "DUDU: Halfway. The source is sending its strongest now." } },
                { "altar_open", new[] { "DUDU: It is quiet. The cave, to the north - go. Quickly." } },
                { "ambush",     new[] { "DUDU: They are guarding it. Activate it - it will only take a moment!" } },
                // The turn: said over the repaired altar, just before the hand appears.
                { "betrayal", new[]
                    {
                        "DUDU: Finally. The last one.",
                        "DUDU: Did you never wonder why a spirit knew so much about people?",
                        "DUDU: I am not a spirit. I am the last of them. And now I have everything you cleansed.",
                    } },
                { "hand", new[] { "JIM: My name was JIM. Come - see what I will make of this world." } },
                // In the void, where the hand is fought.
                { "void", new[]
                    {
                        "JIM: Nothing here but you and me.",
                        "JIM: I will remake the world with my own hand. You were only ever the tool.",
                    } },
                { "hand_half", new[] { "JIM: You were born from my waste. You cannot undo me!" } },
                { "hand_dead", new[]
                    {
                        "JIM: ...So this is what it feels like. To be cleansed.",
                        "JIM: I only wanted to fix it. All of it. I forgot it was never mine to hold.",
                        "JIM: You were born from my waste... and you still chose to clean it.",
                        "JIM: There is a little power left in me. Let it do what I could not.",
                        "JIM: And let me be the last thing the world has to wash away.",
                    } },
            } } },
    };

    /// The lines of the level in scene 'sceneName', or null when it has none.
    public static Level For(string sceneName)
    {
        Level level;
        return Levels.TryGetValue(sceneName, out level) ? level : null;
    }
}
