using System.Diagnostics;
using System.Text;
using CMSStudio.Application.Common;
using CMSStudio.Application.Interfaces;
using CMSStudio.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CMSStudio.Web.Controllers;

public class HomeController(ICmsService cms) : Controller
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var page = await cms.GetHomePageAsync(ct);
        if (page is null)
            return View("EmptyHome");

        ViewData["MetaTitle"] = page.MetaTitle ?? page.Title;
        ViewData["MetaDescription"] = page.MetaDescription ?? page.Summary;
        ViewData["MetaKeywords"] = page.MetaKeywords;
        ViewData["OgImage"] = page.OgImageUrl ?? page.FeaturedImageUrl;
        return View("Page", page);
    }

    [HttpGet("/page/{slug}")]
    public async Task<IActionResult> Page(string slug, CancellationToken ct)
    {
        var page = await cms.GetPublishedPageBySlugAsync(slug, ct);
        if (page is null)
            return NotFound();

        ViewData["MetaTitle"] = page.MetaTitle ?? page.Title;
        ViewData["MetaDescription"] = page.MetaDescription ?? page.Summary;
        ViewData["MetaKeywords"] = page.MetaKeywords;
        ViewData["OgImage"] = page.OgImageUrl ?? page.FeaturedImageUrl;
        return View("Page", page);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

public class BlogController(ICmsService cms) : Controller
{
    [HttpGet("/blog")]
    public async Task<IActionResult> Index(string? q, string? category, string? tag, int page = 1, CancellationToken ct = default)
    {
        var posts = await cms.GetPostsAsync(
            new QueryOptions { Search = q, Page = page, PageSize = 9 },
            publishedOnly: true,
            categorySlug: category,
            tagSlug: tag,
            ct: ct);

        ViewBag.Categories = await cms.GetCategoriesAsync(ct);
        ViewBag.Tags = await cms.GetTagsAsync(ct);
        ViewBag.Search = q;
        ViewBag.ActiveCategory = category;
        ViewBag.ActiveTag = tag;
        ViewData["MetaTitle"] = "Blog — CMS Studio";
        return View(posts);
    }

    [HttpGet("/blog/{slug}")]
    public async Task<IActionResult> Detail(string slug, CancellationToken ct)
    {
        var post = await cms.GetPublishedPostBySlugAsync(slug, ct);
        if (post is null)
            return NotFound();

        ViewData["MetaTitle"] = post.MetaTitle ?? post.Title;
        ViewData["MetaDescription"] = post.MetaDescription ?? post.Excerpt;
        ViewData["MetaKeywords"] = post.MetaKeywords;
        ViewData["OgImage"] = post.FeaturedImageUrl;
        return View(post);
    }
}

public class PublicFormController(IFormService forms) : Controller
{
    [HttpGet("/forms/{slug}")]
    public async Task<IActionResult> Index(string slug, CancellationToken ct)
    {
        var form = await forms.GetPublishedFormBySlugAsync(slug, ct);
        if (form is null)
            return NotFound();
        ViewData["MetaTitle"] = form.Name;
        return View(form);
    }

    [HttpPost("/forms/{slug}")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("public-form")]
    public async Task<IActionResult> Submit(string slug, CancellationToken ct)
    {
        var form = await forms.GetPublishedFormBySlugAsync(slug, ct);
        if (form is null)
            return NotFound();

        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in form.Fields)
        {
            values[field.Name] = Request.Form[field.Name].ToString();
        }
        var honeypot = Request.Form["_website_url"].ToString();
        var result = await forms.SubmitFormAsync(
            slug,
            values,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            honeypot,
            ct);

        if (!result.Succeeded)
        {
            ViewBag.Errors = result.Errors;
            ViewBag.SubmittedValues = values;
            return View("Index", form);
        }

        ViewBag.SuccessMessage = form.SuccessMessage;
        return View("Index", form);
    }
}

public class SitemapController(ICmsService cms) : Controller
{
    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap(CancellationToken ct)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var pages = await cms.GetPagesAsync(new QueryOptions { Page = 1, PageSize = 500 }, publishedOnly: true, ct: ct);
        var posts = await cms.GetPostsAsync(new QueryOptions { Page = 1, PageSize = 500 }, publishedOnly: true, ct: ct);

        var sb = new StringBuilder();
        sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
        sb.AppendLine("""<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">""");
        sb.AppendLine($"  <url><loc>{baseUrl}/</loc><changefreq>weekly</changefreq><priority>1.0</priority></url>");
        sb.AppendLine($"  <url><loc>{baseUrl}/blog</loc><changefreq>daily</changefreq><priority>0.8</priority></url>");

        foreach (var p in pages.Items.Where(x => !x.IsHomePage))
            sb.AppendLine($"  <url><loc>{baseUrl}/page/{Uri.EscapeDataString(p.Slug)}</loc><lastmod>{(p.UpdatedAt ?? p.CreatedAt):yyyy-MM-dd}</lastmod></url>");

        foreach (var p in posts.Items)
            sb.AppendLine($"  <url><loc>{baseUrl}/blog/{Uri.EscapeDataString(p.Slug)}</loc><lastmod>{(p.UpdatedAt ?? p.PublishedAt ?? p.CreatedAt):yyyy-MM-dd}</lastmod></url>");

        sb.AppendLine("</urlset>");
        return Content(sb.ToString(), "application/xml", Encoding.UTF8);
    }

    [HttpGet("/robots.txt")]
    public IActionResult Robots()
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        return Content($"User-agent: *\nDisallow: /Admin/\nSitemap: {baseUrl}/sitemap.xml\n", "text/plain", Encoding.UTF8);
    }
}
