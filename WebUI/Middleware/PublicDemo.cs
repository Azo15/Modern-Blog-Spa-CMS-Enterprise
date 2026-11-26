using DataAccesLayer.Concrete;
using EntityLayer.Concrete;
using EntityLayer.Enum;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using WebUI.Data;

namespace WebUI.Middleware;

public sealed class PublicDemo(RequestDelegate next)
{
    private static readonly HashSet<string> PublicViews = new(StringComparer.Ordinal)
    {
        "Default.Index", "About.Index", "Service.Index", "Service.ServiceDetails", "Galary.Index",
        "Blog.Index", "Blog.Post", "Blog.Comments",
    };

    public async Task InvokeAsync(HttpContext context)
    {
        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        var safeMethod = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
        if (!safeMethod || (context.Request.Path != "/health/ready" &&
            (action is null || !PublicViews.Contains($"{action.ControllerName}.{action.ActionName}"))))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync("Bu işlem salt okunur XSPA demosunda kapalıdır.");
            return;
        }

        await next(context);
    }

    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        await DataSeeder.SyncServiceCatalogAsync(db);
        if (await db.Blogs.AnyAsync()) return;

        var category = new Catagory { Title = "XSPA", IsPublish = true };
        db.Blogs.AddRange(
            new Blog { Title = "XSPA Ritüelleri", Slug = "xspa-rituelleri",
                SubTitle = "XSPA hizmetlerine bir bakış", Content = "<p>XSPA ziyaretçi sayfasındaki ritüelleri ve seansları inceleyin.</p>",
                Image = "img/about-retreat.webp", Catagory = category, PublishStatus = PublishStatus.Published, IsPublish = true },
            new Blog { Title = "İlk Spa Ziyareti", Slug = "ilk-spa-ziyareti",
                SubTitle = "Ziyaret öncesi bilmeniz gerekenler", Content = "<p>Kataloğu açarak seans sürelerini ve hizmet detaylarını karşılaştırın.</p>",
                Image = "img/blog-ilk-spa.webp", Catagory = category, PublishStatus = PublishStatus.Published, IsPublish = true });
        await db.SaveChangesAsync();
    }
}
