using LIFT.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

/// <summary>A specialist can swap a video and choose who sees it, only for their own clients, without leaving or losing files.</summary>
internal static class SpecialistVideoChecks
{
    public static async Task RunAsync(LiftDbContext db, Func<string, Task<Guid>> client, Guid coach, Guid nutritionist, Action<bool, string> check)
    {
        var root = Path.Combine(Path.GetTempPath(), "lift-video-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "Data", "Sql"));
        foreach (var file in Directory.GetFiles(Path.GetFullPath("LIFT/Data/Sql"), "2026-11-25-*.sql")) File.Copy(file, Path.Combine(root, "Data", "Sql", Path.GetFileName(file)));
        try
        {
            var environment = new Phase3Checks.TestEnvironment { ContentRootPath = root };
            static IFormFile Upload(string start = "\0\0\0\0ftypisom....") { var bytes = System.Text.Encoding.ASCII.GetBytes(start); return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Video", "clip.mp4"); }
            string[] Files(string folder) { var path = Path.Combine(root, "App_Data", folder); return Directory.Exists(path) ? Directory.GetFiles(path) : []; }
            const string Link = "https://www.youtube.com/watch?v=OUgsJ8-Vi0E", Embed = "https://www.youtube.com/embed/OUgsJ8-Vi0E";
            Guid first = await client("premium"), second = await client("premium"), stranger = Guid.NewGuid();

            foreach (var (url, valid) in new[] { (Link, true), ("youtu.be/OUgsJ8-Vi0E?t=5", true), ("https://www.youtube.com/shorts/OUgsJ8-Vi0E", true), ("https://m.youtube.com/watch?app=x&v=OUgsJ8-Vi0E&t=3", true),
                ("https://evil.example/watch?v=OUgsJ8-Vi0E", false), ("https://www.youtube.com.evil.example/embed/OUgsJ8-Vi0E", false), ("javascript:alert(1)", false), ("https://www.youtube.com/watch?v=short", false) })
                check((await SpecialistVideoStore.SaveAsync(root, null, url, default)).Video?.YouTubeUrl == (valid ? Embed : null), "video link: " + url);
            check((await SpecialistVideoStore.SaveAsync(root, null, " ", default)).Error is not null && (await SpecialistVideoStore.SaveAsync(root, Upload(), Link, default)).Error is not null &&
                (await SpecialistVideoStore.SaveAsync(root, Upload("not a video file"), null, default)).Error == SpecialistVideoStore.InvalidFile, "a video needs exactly one valid source");

            var videos = new CoachVideoService(db, environment);
            async Task<bool> CoachSees(Guid id) => (await videos.ForClientAsync(id)).Any(x => x.CoachId == coach && x.Exercise == "Bridge");
            check(await videos.UploadAsync(coach, new() { Exercise = "Bridge", Steps = "s", Cues = "c", Mistakes = "m", ShareWithAll = false, ClientIds = [first], Video = Upload() }, default) is null, "coach uploads a file for one client");
            var guide = (await videos.ForCoachAsync(coach)).Single(x => x.Exercise == "Bridge");
            check(await CoachSees(first) && !await CoachSees(second) && Files("coach-videos").Length == 1, "only the chosen client sees the coach video");
            check(await videos.AssignAsync(coach, new() { Id = guide.Id, ClientIds = [second] }, default) is null && !await CoachSees(first) && await CoachSees(second), "coach reassigns a video to another client");
            check(await videos.AssignAsync(coach, new() { Id = guide.Id, ShareWithAll = true }, default) is null && await CoachSees(first) && await CoachSees(second), "coach shares a video with every client");
            check(await videos.AssignAsync(coach, new() { Id = guide.Id, ClientIds = [stranger] }, default) is not null && await videos.AssignAsync(coach, new() { Id = guide.Id }, default) is not null && await CoachSees(first),
                "coach cannot assign to an unrelated client or to nobody");
            check(await videos.AssignAsync(nutritionist, new() { Id = guide.Id, ShareWithAll = true }, default) is not null && await videos.ChangeVideoAsync(nutritionist, new() { Id = guide.Id, VideoUrl = Link }, default) is not null,
                "another specialist cannot change a coach video");
            check(await videos.ChangeVideoAsync(coach, new() { Id = guide.Id, VideoUrl = "https://evil.example/x" }, default) is not null && Files("coach-videos").Length == 1, "a rejected replacement keeps the old video");
            check(await videos.ChangeVideoAsync(coach, new() { Id = guide.Id, VideoUrl = Link }, default) is null && Files("coach-videos").Length == 0 &&
                (await videos.ForClientAsync(first)).Single(x => x.Id == guide.Id).YouTubeUrl == Embed, "a link replaces the file, which is removed");

            var meals = new NutritionVideoService(db, environment);
            async Task<NutritionVideoGuide[]> Seen(Guid id) => (await meals.ForClientAsync(id)).Where(x => x.NutritionistId == nutritionist && x.MealName == "Lentil soup").ToArray();
            check(await meals.SaveAsync(nutritionist, new() { MealName = "Lentil soup", Instructions = "i", ClientIds = [first], Video = Upload() }, default) is null && (await Seen(first)).Length == 1 && (await Seen(second)).Length == 0,
                "nutritionist uploads a file for one client");
            var meal = (await Seen(first)).Single();
            check(await meals.AssignAsync(nutritionist, new() { Id = meal.Id, ClientIds = [first, second] }, default) is null && (await Seen(second)).Single().FileName == meal.FileName && Files("nutrition-videos").Length == 1,
                "nutritionist shares one stored file with two clients");
            await using (var opened = (await meals.OpenForClientAsync(second, (await Seen(second)).Single().Id, default))!.Value.Stream) check(opened.Length > 0, "the added client can open the shared file");
            check(await meals.AssignAsync(nutritionist, new() { Id = meal.Id, ClientIds = [second] }, default) is null && (await Seen(first)).Length == 0 && Files("nutrition-videos").Length == 1, "removing one client keeps the file for the other");
            var remaining = (await Seen(second)).Single();
            check(await meals.AssignAsync(nutritionist, new() { Id = remaining.Id, ShareWithAll = true }, default) is null && (await Seen(first)).Length == 1 && (await Seen(second)).Length == 1, "nutritionist shares a meal video with every client");
            check(await meals.AssignAsync(coach, new() { Id = remaining.Id, ShareWithAll = true }, default) is not null && await meals.AssignAsync(nutritionist, new() { Id = remaining.Id, ClientIds = [stranger] }, default) is not null, "meal videos stay within the nutritionist's own clients");
            var page = GuidancePage.From(new NutritionGuidancePageVm { Clients = [new(first, "A", "", null, "", null, default), new(second, "B", "", null, "", null, default)], Videos = await meals.ForNutritionistAsync(nutritionist) }, _ => "/file");
            check(page.Videos.Count(x => x.Name == "Lentil soup") == 1 && page.Videos.Single(x => x.Name == "Lentil soup").ForAll, "a video shared with several clients is one line in the library");
            check(await meals.ChangeVideoAsync(nutritionist, new() { Id = remaining.Id, VideoUrl = Link }, default) is null && (await Seen(first)).Single().YouTubeUrl == Embed && (await Seen(second)).Single().YouTubeUrl == Embed &&
                Files("nutrition-videos").Length == 0, "changing a meal video changes it for every client and removes the old file");
            check(await meals.DeleteAsync(nutritionist, remaining.Id, default) && (await Seen(first)).Length == 0 && (await Seen(second)).Length == 0, "removing a meal video removes it for every client");
        }
        finally { Directory.Delete(root, true); }
    }
}
