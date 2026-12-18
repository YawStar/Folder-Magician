namespace YawStar.FolderMagician;

/// <summary>
/// Port of GUIEnhance.au3 _GUIEnhanceAnimateTitle (RazerM).
/// The app calls it with defaults: _GUIEnhanceAnimateTitle($frm_Main, $App_Name)
/// which is the SLIDE type.
/// </summary>
internal static class GuiEnhance
{
    public enum TitleAnimation
    {
        Slide = 0, // $GUI_EN_TITLE_SLIDE
        Drop = 1,  // $GUI_EN_TITLE_DROP
        Blink = 2, // $GUI_EN_TITLE_BLINK
    }

    /// <summary>
    /// Animate a window caption.
    /// Slide: param1 = how far right the first char starts (default 100),
    ///        param2 = padding character (default " ").
    /// Drop:  param1 = character the title drops onto (default "_"),
    ///        param2 = sleep between drops in ms (default 50).
    /// Blink: param1 = number of blinks (default 5),
    ///        param2 = delay between changes in ms (default 200).
    /// </summary>
    public static async Task AnimateTitleAsync(
        Form form, string title,
        TitleAnimation type = TitleAnimation.Slide,
        object? param1 = null, object? param2 = null)
    {
        switch (type)
        {
            case TitleAnimation.Slide:
            {
                int buf = param1 is int i ? i : 100;
                string startChr = param2 is string s && s.Length > 0 ? s : " ";

                // First character slides in from the right of the caption:
                // title = (buf spaces) & first char, buf decreasing to 0.
                // The AutoIt loop has no Sleep, so it slides fast. In
                // WinForms Task.Delay(2) actually waits ~15 ms (timer
                // resolution), making 100 steps crawl; step 4 spaces at a
                // time with Delay(1) to match the original speed.
                for (int counter = buf; counter >= 0; counter -= 4)
                {
                    if (form.IsDisposed) return;
                    form.Text = string.Concat(Enumerable.Repeat(startChr, counter))
                                + title[..1];
                    await Task.Delay(1);
                }

                // Characters then build up to the full title, Sleep(5) each
                string str = "";
                foreach (char c in title)
                {
                    if (form.IsDisposed) return;
                    str += c;
                    form.Text = str;
                    await Task.Delay(5);
                }
                break;
            }

            case TitleAnimation.Drop:
            {
                string startChr = param1 is string s && s.Length == 1 ? s : "_";
                int sleep = param2 is int i ? i : 50;

                var placed = new bool[title.Length];
                form.Text = new string(startChr[0], title.Length);
                int complete = 0;
                while (complete < title.Length)
                {
                    int rand;
                    do { rand = Random.Shared.Next(title.Length); }
                    while (placed[rand]);

                    char[] chars = form.Text.ToCharArray();
                    chars[rand] = title[rand];
                    if (form.IsDisposed) return;
                    form.Text = new string(chars);
                    placed[rand] = true;
                    complete = placed.Count(p => p);
                    await Task.Delay(sleep);
                }
                break;
            }

            case TitleAnimation.Blink:
            {
                int blinks = param1 is int b ? b : 5;
                int delay = param2 is int d ? d : 200;
                for (int i = 0; i < blinks; i++)
                {
                    if (form.IsDisposed) return;
                    form.Text = "";
                    await Task.Delay(delay);
                    if (form.IsDisposed) return;
                    form.Text = title;
                    await Task.Delay(delay);
                }
                break;
            }
        }

        if (!form.IsDisposed) form.Text = title;
    }
}
