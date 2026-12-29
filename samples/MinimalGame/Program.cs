using KotoPeek.Hosting;
using MinimalGame;

// A "game" that shows one line of text, and a player who holds the pop-up key over a word.
// What it looks like is saved as a picture.
string folder = args.Length > 0 ? args[0] : Path.Combine(AppContext.BaseDirectory, "KotoPeek");
var game = new MyGame("今日は海で大きい魚を見つけた。");
using (var mod = new KotoPeekMod(game, folder, Console.WriteLine))
{
    game.Player.Mouse = game.CenterOf("魚");
    game.Player.HeldKey = "Left Alt";
    // The dictionaries are read first, which can take a minute. After that, the pop-up is there at once.
    for (int frame = 0, shown = 0; frame < 6000 && shown < 60; frame++)
    {
        game.StartFrame();
        mod.Update(seconds: 1 / 60f);
        mod.ColorWords();
        if (game.ShowsWindow) shown++;
        Thread.Sleep(16);
    }
    game.SavePicture(Path.Combine(folder, "screen.png"));
}
Console.WriteLine($"Saved as {Path.Combine(folder, "screen.png")}");
