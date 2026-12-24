using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Common;
using CMSStudio.Domain.Entities.CMS;
using CMSStudio.Domain.Entities.CRM;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Domain.Entities.Security;
using CMSStudio.Domain.Enums;
using CMSStudio.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CMSStudio.Infrastructure.Persistence;

public static class ExtendedDemoSeeder
{
    public static async Task SeedAsync(
        ApplicationDbContext db,
        IServiceProvider sp,
        UserManager<ApplicationUser> userManager,
        Dictionary<string, ApplicationRole> rolesMap)
    {
        var modSvc = sp.GetRequiredService<IDynamicModuleService>();
        var recSvc = sp.GetRequiredService<IDynamicRecordService>();
        var formSvc = sp.GetRequiredService<IFormService>();
        var wfSvc = sp.GetRequiredService<IWorkflowService>();
        var repSvc = sp.GetRequiredService<IReportService>();

        // 1. Additional team users across roles
        var demoUsers = new (string Email, string Name, string Title, string Role)[]
        {
            ("elena.editor@cmsstudio.local", "Elena Martinez", "Content Strategist", AppRoles.Editor),
            ("marcus.crm@cmsstudio.local", "Marcus Vance", "RevOps Manager", AppRoles.CrmManager),
            ("priya.emp@cmsstudio.local", "Priya Nair", "Senior Product Manager", AppRoles.Employee),
            ("david.viewer@cmsstudio.local", "David Chen", "Executive Analyst", AppRoles.Viewer)
        };

        foreach (var (email, name, title, role) in demoUsers)
        {
            if (await userManager.FindByEmailAsync(email) is null)
            {
                var u = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = name,
                    JobTitle = title,
                    IsActive = true,
                    LastLoginAt = DateTimeOffset.UtcNow.AddHours(-Random.Shared.Next(2, 72))
                };
                var res = await userManager.CreateAsync(u, "Demo@12345!");
                if (res.Succeeded)
                    await userManager.AddToRoleAsync(u, role);
            }
        }

        // 2. Additional CMS Pages
        var extraPages = new (string Title, string Slug, string Summary, string Html, int Order)[]
        {
            (
                "Simple, Transparent Pricing",
                "pricing",
                "Start open-source on your own SQL Server or scale to multi-tenant SaaS.",
                """
                <div class="row g-4">
                  <div class="col-md-4"><div class="p-4 border rounded-4 h-100"><h5 class="fw-bold">Community</h5><div class="display-6 fw-bold my-2">$0</div><p class="text-muted small">Open-source MIT license, unlimited custom modules, SQL Server storage, and REST API.</p></div></div>
                  <div class="col-md-4"><div class="p-4 border border-primary rounded-4 h-100 shadow-sm"><span class="badge bg-primary mb-2">Most Popular</span><h5 class="fw-bold">Growth SaaS</h5><div class="display-6 fw-bold my-2">$79<span class="fs-6 text-muted">/mo</span></div><p class="text-muted small">Multi-workspace isolation, automated workflows, SMTP delivery, and priority support.</p></div></div>
                  <div class="col-md-4"><div class="p-4 border rounded-4 h-100"><h5 class="fw-bold">Enterprise</h5><div class="display-6 fw-bold my-2">Custom</div><p class="text-muted small">Dedicated hosting, SSO/OIDC, custom SLA, security audits, and architecture onboarding.</p></div></div>
                </div>
                """,
                4
            ),
            (
                "Enterprise Security Architecture",
                "security",
                "Defense-in-depth controls protecting your content, records, uploads, and APIs.",
                """
                <div class="row g-4">
                  <div class="col-md-6"><h5 class="fw-bold">Server-Side Access Control</h5><p class="text-muted">Every route, API endpoint, and dynamic module checks ASP.NET Core Identity policies plus module- and record-level scopes.</p></div>
                  <div class="col-md-6"><h5 class="fw-bold">Validated File Uploads</h5><p class="text-muted">Magic-byte signature verification rejects spoofed extensions, and files are stored under randomized GUID names.</p></div>
                  <div class="col-md-6"><h5 class="fw-bold">CSV &amp; Formula Safety</h5><p class="text-muted">CSV exports neutralize spreadsheet formula injection (CWE-1236). Formula fields use a strict arithmetic parser — never <code>eval</code> or dynamic SQL.</p></div>
                  <div class="col-md-6"><h5 class="fw-bold">Audit Trail &amp; Isolation</h5><p class="text-muted">Immutable audit logs capture security, schema, and record mutations while EF Core global filters enforce tenant boundaries.</p></div>
                </div>
                """,
                5
            ),
            (
                "Frequently Asked Questions",
                "faq",
                "Answers to common architecture, deployment, and extensibility questions.",
                """
                <h6 class="fw-bold">Does CMS Studio create physical SQL tables per module?</h6>
                <p class="text-muted mb-4">No. Modules and fields are stored in metadata tables, and values are persisted in typed, indexed columns inside <code>DynamicRecordValues</code> — keeping migrations, backups, and tenant isolation rock-solid.</p>
                <h6 class="fw-bold">Can I query custom modules over REST API?</h6>
                <p class="text-muted mb-4">Yes. Every published module is immediately exposed at <code>/api/v1/modules/{slug}/records</code> with JWT authentication, filtering, sorting, and pagination.</p>
                <h6 class="fw-bold">Are unpublished draft pages ever visible publicly?</h6>
                <p class="text-muted mb-0">Never. Public routes and sitemaps explicitly filter on <code>ContentStatus.Published</code> and return HTTP 404 for drafts.</p>
                """,
                6
            )
        };

        foreach (var (title, slug, summary, html, order) in extraPages)
        {
            if (!await db.Pages.AnyAsync(p => p.Slug == slug))
            {
                db.Pages.Add(new Page
                {
                    Title = title,
                    Slug = slug,
                    Summary = summary,
                    ContentHtml = html,
                    Status = ContentStatus.Published,
                    SortOrder = order,
                    AuthorName = "Elena Martinez",
                    PublishedAt = DateTimeOffset.UtcNow.AddDays(-order),
                    MetaTitle = $"{title} — CMS Studio",
                    MetaDescription = summary
                });
            }
        }
        await db.SaveChangesAsync();

        // Update header menu with Pricing & Security if missing
        var headerMenu = await db.Menus.Include(m => m.Items).FirstOrDefaultAsync(m => m.Code == "header");
        if (headerMenu is not null)
        {
            var pricingPage = await db.Pages.FirstOrDefaultAsync(p => p.Slug == "pricing");
            if (pricingPage is not null && !headerMenu.Items.Any(i => i.PageId == pricingPage.Id))
            {
                db.MenuItems.Add(new MenuItem { MenuId = headerMenu.Id, Title = "Pricing", PageId = pricingPage.Id, SortOrder = 3, IsEnabled = true });
                await db.SaveChangesAsync();
            }
        }

        // 3. Additional Categories, Tags & Blog Posts
        var catCase = await db.Categories.FirstOrDefaultAsync(c => c.Slug == "case-studies")
            ?? db.Categories.Add(new Category { Name = "Case Studies", Slug = "case-studies", Description = "Real-world implementations across industries." }).Entity;
        var catEng = await db.Categories.FirstOrDefaultAsync(c => c.Slug == "engineering")
            ?? db.Categories.Add(new Category { Name = "Engineering", Slug = "engineering", Description = "Deep dives into .NET 10, EF Core, and architecture." }).Entity;
        await db.SaveChangesAsync();

        var tagApi = await db.Tags.FirstOrDefaultAsync(t => t.Slug == "rest-api") ?? db.Tags.Add(new Tag { Name = "REST API", Slug = "rest-api" }).Entity;
        var tagAuto = await db.Tags.FirstOrDefaultAsync(t => t.Slug == "automation") ?? db.Tags.Add(new Tag { Name = "Automation", Slug = "automation" }).Entity;
        await db.SaveChangesAsync();

        var extraPosts = new (string Title, string Slug, string Excerpt, string Html, Category Cat, Tag Tag, int DaysAgo, int Views)[]
        {
            (
                "How Agencies Replace Five SaaS Tools with One Dynamic Platform",
                "agencies-replace-five-saas-tools",
                "A look at consolidating client websites, lead intake forms, project tracking, and invoicing inside CMS Studio.",
                "<p>Digital agencies often juggle a CMS, a spreadsheet-based project tracker, a standalone form builder, and an internal directory. By unifying those workflows on top of a single metadata-driven SQL Server platform, teams eliminate brittle Zapier glue and keep permissions centralized.</p><p>With CMS Studio, every new client portal or internal workflow starts as a configurable module — published directly to the sidebar in seconds.</p>",
                catCase, tagAuto, 12, 184
            ),
            (
                "Zero-Trust Module APIs with JWT & Permission Policies in ASP.NET Core 10",
                "zero-trust-module-apis-aspnet-core-10",
                "How CMS Studio dynamically enforces module- and record-level access across both Razor views and REST endpoints.",
                "<p>Hiding buttons in the UI is never authorization. CMS Studio implements a unified <code>IPermissionService</code> that evaluates role grants, explicit user overrides, per-module CRUD flags, and record-ownership scopes (<code>All</code>, <code>Own</code>, <code>None</code>) on every HTTP request.</p>",
                catEng, tagApi, 9, 241
            ),
            (
                "Building Safe Formula Fields Without eval() or Dynamic SQL",
                "safe-formula-fields-without-eval",
                "Inside our recursive-descent arithmetic parser powering real-time CRM calculations like Invoice totals and Inventory values.",
                "<p>No-code platforms frequently introduce remote code execution risks when evaluating user-defined formulas. CMS Studio ships a compact, zero-dependency recursive-descent parser supporting numeric literals, parentheses, arithmetic operators, and bracketed field tokens such as <code>[quantity] * [unit_price]</code>.</p>",
                catEng, tagAuto, 6, 312
            ),
            (
                "Connecting Public Forms Directly to Your Sales Pipeline",
                "public-forms-to-sales-pipeline",
                "Capture website inquiries with honeypot spam protection and automatically trigger lead workflows and admin alerts.",
                "<p>CMS Studio forms live at SEO-friendly <code>/forms/{slug}</code> URLs and map directly onto target Dynamic CRM modules. When a visitor submits the Contact or Demo Request form, a CRM record is created, audit-logged, and routed through active workflow rules immediately.</p>",
                catCase, tagApi, 3, 159
            )
        };

        foreach (var (title, slug, excerpt, html, cat, tag, daysAgo, views) in extraPosts)
        {
            if (!await db.Posts.AnyAsync(p => p.Slug == slug))
            {
                var p = new Post
                {
                    Title = title, Slug = slug, Excerpt = excerpt, ContentHtml = html,
                    CategoryId = cat.Id, Status = ContentStatus.Published,
                    AuthorName = "Elena Martinez", ViewCount = views,
                    PublishedAt = DateTimeOffset.UtcNow.AddDays(-daysAgo),
                    MetaTitle = title, MetaDescription = excerpt
                };
                db.Posts.Add(p);
                await db.SaveChangesAsync();
                db.PostTags.Add(new PostTag { PostId = p.Id, TagId = tag.Id });
            }
        }
        await db.SaveChangesAsync();

        // 4. Load existing core module IDs
        var empMod = await modSvc.GetModuleBySlugAsync("employees");
        var custMod = await modSvc.GetModuleBySlugAsync("customers");
        var projMod = await modSvc.GetModuleBySlugAsync("projects");
        var leadMod = await modSvc.GetModuleBySlugAsync("leads");

        if (empMod is null || custMod is null || projMod is null || leadMod is null)
            return;

        // Top up core modules with more realistic records if below target counts
        if (empMod.RecordCount < 12)
        {
            var moreEmps = new[]
            {
                new Dictionary<string, string?> { ["name"] = "Rohan Kulkarni", ["email"] = "rohan.kulkarni@cmsstudio.local", ["phone"] = "+1 555-0107", ["department"] = "Engineering", ["joining_date"] = "2024-09-12", ["salary"] = "118000", ["status"] = "Active" },
                new Dictionary<string, string?> { ["name"] = "Maya Lin", ["email"] = "maya.lin@cmsstudio.local", ["phone"] = "+1 555-0108", ["department"] = "Product", ["joining_date"] = "2025-02-01", ["salary"] = "108000", ["status"] = "Active" },
                new Dictionary<string, string?> { ["name"] = "Carlos Mendez", ["email"] = "carlos.mendez@cmsstudio.local", ["phone"] = "+1 555-0109", ["department"] = "Sales", ["joining_date"] = "2024-04-15", ["salary"] = "96000", ["status"] = "Active" },
                new Dictionary<string, string?> { ["name"] = "Ananya Verma", ["email"] = "ananya.verma@cmsstudio.local", ["phone"] = "+1 555-0110", ["department"] = "HR", ["joining_date"] = "2023-07-03", ["salary"] = "87000", ["status"] = "Active" },
                new Dictionary<string, string?> { ["name"] = "Noah Gallagher", ["email"] = "noah.gallagher@cmsstudio.local", ["phone"] = "+1 555-0111", ["department"] = "Engineering", ["joining_date"] = "2026-01-19", ["salary"] = "102000", ["status"] = "Active" },
                new Dictionary<string, string?> { ["name"] = "Zara Ahmed", ["email"] = "zara.ahmed@cmsstudio.local", ["phone"] = "+1 555-0112", ["department"] = "Marketing", ["joining_date"] = "2025-10-06", ["salary"] = "81000", ["status"] = "Active" }
            };
            foreach (var e in moreEmps)
                await recSvc.CreateRecordAsync("employees", e);
        }

        if (custMod.RecordCount < 8)
        {
            var moreCusts = new[]
            {
                new Dictionary<string, string?> { ["customer_name"] = "Victor Alvarez", ["company"] = "CloudScale Systems", ["email"] = "victor@cloudscale.example", ["phone"] = "+1 555-0204", ["address"] = "210 Mission St, San Francisco, CA", ["status"] = "Active" },
                new Dictionary<string, string?> { ["customer_name"] = "Isabella Rossi", ["company"] = "Verdant Retail Group", ["email"] = "isabella@verdantretail.example", ["phone"] = "+1 555-0205", ["address"] = "550 W Adams St, Chicago, IL", ["status"] = "Active" },
                new Dictionary<string, string?> { ["customer_name"] = "Arjun Menon", ["company"] = "FinBridge Capital", ["email"] = "arjun@finbridge.example", ["phone"] = "+1 555-0206", ["address"] = "100 Federal St, Boston, MA", ["status"] = "Active" },
                new Dictionary<string, string?> { ["customer_name"] = "Grace Liu", ["company"] = "Aurora BioLabs", ["email"] = "grace@aurorabiolabs.example", ["phone"] = "+1 555-0207", ["address"] = "3000 Sand Hill Rd, Menlo Park, CA", ["status"] = "Prospect" },
                new Dictionary<string, string?> { ["customer_name"] = "Lucas Weber", ["company"] = "Nordic Marine Corp", ["email"] = "lucas@nordicmarine.example", ["phone"] = "+1 555-0208", ["address"] = "1401 4th Ave, Seattle, WA", ["status"] = "Churned" }
            };
            foreach (var c in moreCusts)
                await recSvc.CreateRecordAsync("customers", c);
        }

        var emps = await db.DynamicRecords.AsNoTracking().Where(r => r.DynamicModuleId == empMod.Id).ToListAsync();
        var custs = await db.DynamicRecords.AsNoTracking().Where(r => r.DynamicModuleId == custMod.Id).ToListAsync();

        string PickEmp(int i) => emps[i % emps.Count].Id.ToString();
        string PickCust(int i) => custs[i % custs.Count].Id.ToString();

        if (projMod.RecordCount < 10 && custs.Count > 0 && emps.Count > 0)
        {
            var moreProjs = new[]
            {
                new Dictionary<string, string?> { ["project_name"] = "Global Inventory Consolidation", ["customer"] = PickCust(3), ["project_manager"] = PickEmp(0), ["start_date"] = "2026-08-01", ["end_date"] = "2027-02-28", ["budget"] = "145000", ["status"] = "In Progress" },
                new Dictionary<string, string?> { ["project_name"] = "Omnichannel Retail Launch", ["customer"] = PickCust(4), ["project_manager"] = PickEmp(1), ["start_date"] = "2026-11-01", ["end_date"] = "2027-05-01", ["budget"] = "98000", ["status"] = "Planning" },
                new Dictionary<string, string?> { ["project_name"] = "Investor Reporting Hub", ["customer"] = PickCust(5), ["project_manager"] = PickEmp(6), ["start_date"] = "2026-06-10", ["end_date"] = "2026-12-20", ["budget"] = "112000", ["status"] = "Completed" },
                new Dictionary<string, string?> { ["project_name"] = "Clinical Trial Docs Portal", ["customer"] = PickCust(6), ["project_manager"] = PickEmp(7), ["start_date"] = "2027-01-15", ["end_date"] = "2027-06-30", ["budget"] = "78000", ["status"] = "Planning" },
                new Dictionary<string, string?> { ["project_name"] = "Vessel Maintenance Tracker", ["customer"] = PickCust(7), ["project_manager"] = PickEmp(0), ["start_date"] = "2026-03-01", ["end_date"] = "2026-09-30", ["budget"] = "56000", ["status"] = "On Hold" },
                new Dictionary<string, string?> { ["project_name"] = "B2B Partner API Gateway", ["customer"] = PickCust(3), ["project_manager"] = PickEmp(6), ["start_date"] = "2026-09-15", ["end_date"] = "2027-01-31", ["budget"] = "134000", ["status"] = "In Progress" }
            };
            foreach (var p in moreProjs)
                await recSvc.CreateRecordAsync("projects", p);
        }

        if (leadMod.RecordCount < 12 && emps.Count > 0)
        {
            var moreLeads = new[]
            {
                new Dictionary<string, string?> { ["lead_name"] = "Stratos Aerospace Portal", ["email"] = "it@stratosaero.example", ["phone"] = "+1 555-0305", ["source"] = "LinkedIn", ["assigned_employee"] = PickEmp(2), ["deal_value"] = "165000", ["status"] = "Proposal", ["notes"] = "Multi-tenant supplier CRM." },
                new Dictionary<string, string?> { ["lead_name"] = "GreenLeaf Grocers Chain", ["email"] = "digital@greenleaf.example", ["phone"] = "+1 555-0306", ["source"] = "Website", ["assigned_employee"] = PickEmp(8), ["deal_value"] = "42000", ["status"] = "Contacted", ["notes"] = "Store inventory + vendor logs." },
                new Dictionary<string, string?> { ["lead_name"] = "Meridian Law Partners", ["email"] = "ops@meridianlaw.example", ["phone"] = "+1 555-0307", ["source"] = "Referral", ["assigned_employee"] = PickEmp(2), ["deal_value"] = "88000", ["status"] = "Qualified", ["notes"] = "Client intake forms + case docs." },
                new Dictionary<string, string?> { ["lead_name"] = "Kinetix Fitness Studios", ["email"] = "growth@kinetix.example", ["phone"] = "+1 555-0308", ["source"] = "Event", ["assigned_employee"] = PickEmp(8), ["deal_value"] = "34000", ["status"] = "New", ["notes"] = "Franchise microsites & leads." },
                new Dictionary<string, string?> { ["lead_name"] = "Pacific Solar Energy", ["email"] = "sales@pacificsolar.example", ["phone"] = "+1 555-0309", ["source"] = "Website", ["assigned_employee"] = PickEmp(2), ["deal_value"] = "118000", ["status"] = "Won", ["notes"] = "Installation pipeline tracker." },
                new Dictionary<string, string?> { ["lead_name"] = "NovaEd Online Learning", ["email"] = "hello@novaed.example", ["phone"] = "+1 555-0310", ["source"] = "Cold Outreach", ["assigned_employee"] = PickEmp(8), ["deal_value"] = "22000", ["status"] = "Lost", ["notes"] = "Postponed to FY28." },
                new Dictionary<string, string?> { ["lead_name"] = "Summit Hospitality Group", ["email"] = "tech@summithospitality.example", ["phone"] = "+1 555-0311", ["source"] = "Referral", ["assigned_employee"] = PickEmp(2), ["deal_value"] = "94000", ["status"] = "Qualified", ["notes"] = "Property & booking directory." },
                new Dictionary<string, string?> { ["lead_name"] = "Cobalt Robotics Labs", ["email"] = "procurement@cobaltrobotics.example", ["phone"] = "+1 555-0312", ["source"] = "LinkedIn", ["assigned_employee"] = PickEmp(8), ["deal_value"] = "61000", ["status"] = "Contacted", ["notes"] = "Asset tracking + ticket desk." }
            };
            foreach (var l in moreLeads)
                await recSvc.CreateRecordAsync("leads", l);
        }

        var projs = await db.DynamicRecords.AsNoTracking().Where(r => r.DynamicModuleId == projMod.Id).ToListAsync();
        string PickProj(int i) => projs[i % projs.Count].Id.ToString();

        // 5. NEW MODULE: Properties (Real Estate)
        if (await modSvc.GetModuleBySlugAsync("properties") is null)
        {
            var mod = (await modSvc.SaveModuleAsync(new()
            {
                Name = "Property", DisplayName = "Property", PluralName = "Properties", Slug = "properties",
                Description = "Manage residential and commercial real estate listings, pricing, and assigned agents.",
                Icon = "bi-house-door", NavigationGroup = "Operations", SortOrder = 50, AutoNumberPrefix = "PRP-"
            })).Value!;

            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "property_code", Label = "Property Code", FieldType = DynamicFieldType.AutoNumber, AutoNumberPrefix = "PRP-", IsReadOnly = true, ShowInGrid = true, SortOrder = 10 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "title", Label = "Listing Title", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 20 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "city", Label = "City", FieldType = DynamicFieldType.Text, IsRequired = true, IsFilterable = true, ShowInGrid = true, SortOrder = 30 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "property_type", Label = "Type", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Commercial,Apartment,Villa,Warehouse,Land", IsFilterable = true, ShowInGrid = true, SortOrder = 40 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "area_sqft", Label = "Area (sq ft)", FieldType = DynamicFieldType.Integer, MinValue = 100, ShowInGrid = true, SortOrder = 50 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "price", Label = "Price", FieldType = DynamicFieldType.Currency, MinValue = 0, ShowInGrid = true, SortOrder = 60 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "agent", Label = "Listing Agent", FieldType = DynamicFieldType.Lookup, TargetModuleId = empMod.Id, ShowInGrid = true, SortOrder = 70 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = mod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Available,Under Offer,Sold,Leased", DefaultValue = "Available", IsFilterable = true, ShowInGrid = true, SortOrder = 80 });
            await modSvc.PublishModuleAsync(mod.Id);
            await GrantDefaultModulePermissionsAsync(db, mod.Id, rolesMap);

            var props = new[]
            {
                new Dictionary<string, string?> { ["title"] = "Skyline Office Suite 14B", ["city"] = "San Francisco", ["property_type"] = "Commercial", ["area_sqft"] = "4200", ["price"] = "1850000", ["agent"] = PickEmp(2), ["status"] = "Available" },
                new Dictionary<string, string?> { ["title"] = "Harborview Penthouse Loft", ["city"] = "Seattle", ["property_type"] = "Apartment", ["area_sqft"] = "2450", ["price"] = "980000", ["agent"] = PickEmp(8), ["status"] = "Under Offer" },
                new Dictionary<string, string?> { ["title"] = "Oakridge Tech Warehouse", ["city"] = "Austin", ["property_type"] = "Warehouse", ["area_sqft"] = "18500", ["price"] = "2600000", ["agent"] = PickEmp(2), ["status"] = "Available" },
                new Dictionary<string, string?> { ["title"] = "Cypress Garden Villa", ["city"] = "Austin", ["property_type"] = "Villa", ["area_sqft"] = "3800", ["price"] = "1290000", ["agent"] = PickEmp(8), ["status"] = "Sold" },
                new Dictionary<string, string?> { ["title"] = "Midtown Retail Corner", ["city"] = "Chicago", ["property_type"] = "Commercial", ["area_sqft"] = "3100", ["price"] = "1420000", ["agent"] = PickEmp(2), ["status"] = "Leased" },
                new Dictionary<string, string?> { ["title"] = "Innovation Park Parcel 7", ["city"] = "Boston", ["property_type"] = "Land", ["area_sqft"] = "42000", ["price"] = "3400000", ["agent"] = PickEmp(8), ["status"] = "Available" }
            };
            foreach (var p in props) await recSvc.CreateRecordAsync("properties", p);
        }

        // 6. NEW MODULE: Inventory (with live Formula field!)
        DynamicModuleDetailDto? invMod = await modSvc.GetModuleBySlugAsync("inventory");
        if (invMod is null)
        {
            invMod = (await modSvc.SaveModuleAsync(new()
            {
                Name = "Inventory Item", DisplayName = "Inventory Item", PluralName = "Inventory", Slug = "inventory",
                Description = "Stock control with live formula-computed Total Value ([quantity] * [unit_price]).",
                Icon = "bi-box-seam", NavigationGroup = "Operations", SortOrder = 60, AutoNumberPrefix = "SKU-"
            })).Value!;

            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "sku", Label = "SKU", FieldType = DynamicFieldType.AutoNumber, AutoNumberPrefix = "SKU-", IsReadOnly = true, ShowInGrid = true, SortOrder = 10 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "item_name", Label = "Item Name", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 20 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "category", Label = "Category", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Hardware,Networking,Office Gear,Software Licenses,Accessories", IsFilterable = true, ShowInGrid = true, SortOrder = 30 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "quantity", Label = "Quantity", FieldType = DynamicFieldType.Integer, MinValue = 0, ShowInGrid = true, SortOrder = 40 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "unit_price", Label = "Unit Price", FieldType = DynamicFieldType.Currency, MinValue = 0, ShowInGrid = true, SortOrder = 50 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "total_value", Label = "Total Value", FieldType = DynamicFieldType.Formula, FormulaExpression = "[quantity] * [unit_price]", IsReadOnly = true, ShowInGrid = true, SortOrder = 60 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "in_stock", Label = "In Stock", FieldType = DynamicFieldType.Boolean, DefaultValue = "true", ShowInGrid = true, SortOrder = 70 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = invMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Optimal,Low Stock,Reorder Needed", DefaultValue = "Optimal", IsFilterable = true, ShowInGrid = true, SortOrder = 80 });
            await modSvc.PublishModuleAsync(invMod.Id);
            await GrantDefaultModulePermissionsAsync(db, invMod.Id, rolesMap);

            var items = new[]
            {
                new Dictionary<string, string?> { ["item_name"] = "ThinkPad X1 Carbon Gen 13", ["category"] = "Hardware", ["quantity"] = "24", ["unit_price"] = "1850", ["in_stock"] = "true", ["status"] = "Optimal" },
                new Dictionary<string, string?> { ["item_name"] = "Dell UltraSharp 32\" 4K Monitor", ["category"] = "Hardware", ["quantity"] = "36", ["unit_price"] = "740", ["in_stock"] = "true", ["status"] = "Optimal" },
                new Dictionary<string, string?> { ["item_name"] = "Enterprise Wi-Fi 7 Access Point", ["category"] = "Networking", ["quantity"] = "12", ["unit_price"] = "495", ["in_stock"] = "true", ["status"] = "Low Stock" },
                new Dictionary<string, string?> { ["item_name"] = "48-Port Managed PoE+ Switch", ["category"] = "Networking", ["quantity"] = "5", ["unit_price"] = "1290", ["in_stock"] = "true", ["status"] = "Reorder Needed" },
                new Dictionary<string, string?> { ["item_name"] = "Ergonomic Mesh Task Chair", ["category"] = "Office Gear", ["quantity"] = "40", ["unit_price"] = "560", ["in_stock"] = "true", ["status"] = "Optimal" },
                new Dictionary<string, string?> { ["item_name"] = "Visual Studio Enterprise Seat", ["category"] = "Software Licenses", ["quantity"] = "18", ["unit_price"] = "2500", ["in_stock"] = "true", ["status"] = "Optimal" },
                new Dictionary<string, string?> { ["item_name"] = "USB-C Thunderbolt 4 Dock", ["category"] = "Accessories", ["quantity"] = "8", ["unit_price"] = "285", ["in_stock"] = "true", ["status"] = "Low Stock" },
                new Dictionary<string, string?> { ["item_name"] = "YubiKey 5C NFC Security Key", ["category"] = "Accessories", ["quantity"] = "50", ["unit_price"] = "55", ["in_stock"] = "true", ["status"] = "Optimal" }
            };
            foreach (var it in items) await recSvc.CreateRecordAsync("inventory", it);
        }

        // 7. NEW MODULE: Invoices (linked to Customers & Projects + tax Formula!)
        DynamicModuleDetailDto? billMod = await modSvc.GetModuleBySlugAsync("invoices");
        if (billMod is null)
        {
            billMod = (await modSvc.SaveModuleAsync(new()
            {
                Name = "Invoice", DisplayName = "Invoice", PluralName = "Invoices", Slug = "invoices",
                Description = "Client billing linked to Customers & Projects with formula-calculated Grand Total.",
                Icon = "bi-receipt", NavigationGroup = "Finance", SortOrder = 70, AutoNumberPrefix = "INV-"
            })).Value!;

            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "invoice_no", Label = "Invoice #", FieldType = DynamicFieldType.AutoNumber, AutoNumberPrefix = "INV-", IsReadOnly = true, ShowInGrid = true, SortOrder = 10 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "title", Label = "Description", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 20 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "customer", Label = "Customer", FieldType = DynamicFieldType.Relation, TargetModuleId = custMod.Id, IsRequired = true, ShowInGrid = true, SortOrder = 30 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "project", Label = "Project", FieldType = DynamicFieldType.Lookup, TargetModuleId = projMod.Id, ShowInGrid = true, SortOrder = 40 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "due_date", Label = "Due Date", FieldType = DynamicFieldType.Date, ShowInGrid = true, SortOrder = 50 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "subtotal", Label = "Subtotal", FieldType = DynamicFieldType.Currency, MinValue = 0, ShowInGrid = true, SortOrder = 60 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "tax_rate", Label = "Tax %", FieldType = DynamicFieldType.Decimal, DefaultValue = "10", ShowInGrid = false, SortOrder = 70 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "grand_total", Label = "Grand Total", FieldType = DynamicFieldType.Formula, FormulaExpression = "[subtotal] + ([subtotal] * [tax_rate] / 100)", IsReadOnly = true, ShowInGrid = true, SortOrder = 80 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = billMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Draft,Sent,Paid,Overdue", DefaultValue = "Draft", IsFilterable = true, ShowInGrid = true, SortOrder = 90 });
            await modSvc.PublishModuleAsync(billMod.Id);
            await GrantDefaultModulePermissionsAsync(db, billMod.Id, rolesMap);

            var invs = new[]
            {
                new Dictionary<string, string?> { ["title"] = "Portal Redesign — Milestone 1", ["customer"] = PickCust(0), ["project"] = PickProj(0), ["due_date"] = "2026-11-30", ["subtotal"] = "28000", ["tax_rate"] = "10", ["status"] = "Paid" },
                new Dictionary<string, string?> { ["title"] = "Portal Redesign — Milestone 2", ["customer"] = PickCust(0), ["project"] = PickProj(0), ["due_date"] = "2027-01-15", ["subtotal"] = "32000", ["tax_rate"] = "10", ["status"] = "Sent" },
                new Dictionary<string, string?> { ["title"] = "Fleet Dashboard Phase 1", ["customer"] = PickCust(1), ["project"] = PickProj(1), ["due_date"] = "2026-12-10", ["subtotal"] = "45000", ["tax_rate"] = "8", ["status"] = "Paid" },
                new Dictionary<string, string?> { ["title"] = "Fleet Dashboard Cloud Setup", ["customer"] = PickCust(1), ["project"] = PickProj(1), ["due_date"] = "2026-12-20", ["subtotal"] = "18500", ["tax_rate"] = "8", ["status"] = "Overdue" },
                new Dictionary<string, string?> { ["title"] = "SEO Content Migration Final", ["customer"] = PickCust(0), ["project"] = PickProj(3), ["due_date"] = "2026-09-01", ["subtotal"] = "32000", ["tax_rate"] = "10", ["status"] = "Paid" },
                new Dictionary<string, string?> { ["title"] = "Inventory Consolidation Discovery", ["customer"] = PickCust(3), ["project"] = PickProj(4), ["due_date"] = "2027-01-25", ["subtotal"] = "24000", ["tax_rate"] = "10", ["status"] = "Sent" },
                new Dictionary<string, string?> { ["title"] = "Investor Reporting Hub Launch", ["customer"] = PickCust(5), ["project"] = PickProj(6), ["due_date"] = "2026-12-31", ["subtotal"] = "56000", ["tax_rate"] = "12", ["status"] = "Paid" },
                new Dictionary<string, string?> { ["title"] = "Retail Launch Architecture Draft", ["customer"] = PickCust(4), ["project"] = PickProj(5), ["due_date"] = "2027-02-10", ["subtotal"] = "19500", ["tax_rate"] = "10", ["status"] = "Draft" }
            };
            foreach (var inv in invs) await recSvc.CreateRecordAsync("invoices", inv);
        }

        // 8. NEW MODULE: Support Tickets
        DynamicModuleDetailDto? tktMod = await modSvc.GetModuleBySlugAsync("support-tickets");
        if (tktMod is null)
        {
            tktMod = (await modSvc.SaveModuleAsync(new()
            {
                Name = "Support Ticket", DisplayName = "Ticket", PluralName = "Support Tickets", Slug = "support-tickets",
                Description = "Track customer support requests, SLA priorities, and agent assignments.",
                Icon = "bi-ticket-perforated", NavigationGroup = "Operations", SortOrder = 80, AutoNumberPrefix = "TKT-"
            })).Value!;

            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "ticket_no", Label = "Ticket #", FieldType = DynamicFieldType.AutoNumber, AutoNumberPrefix = "TKT-", IsReadOnly = true, ShowInGrid = true, SortOrder = 10 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "subject", Label = "Subject", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 20 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "customer", Label = "Customer", FieldType = DynamicFieldType.Relation, TargetModuleId = custMod.Id, ShowInGrid = true, SortOrder = 30 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "assigned_to", Label = "Assigned Agent", FieldType = DynamicFieldType.Lookup, TargetModuleId = empMod.Id, ShowInGrid = true, SortOrder = 40 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "priority", Label = "Priority", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Low,Medium,High,Critical", DefaultValue = "Medium", IsFilterable = true, ShowInGrid = true, SortOrder = 50 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "channel", Label = "Channel", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Email,Web Form,Phone,Slack", DefaultValue = "Email", IsFilterable = true, ShowInGrid = true, SortOrder = 60 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Open,In Progress,Waiting,Resolved,Closed", DefaultValue = "Open", IsFilterable = true, ShowInGrid = true, SortOrder = 70 });
            await modSvc.SaveFieldAsync(new() { DynamicModuleId = tktMod.Id, Name = "description", Label = "Description", FieldType = DynamicFieldType.Textarea, ColumnSpan = 12, ShowInGrid = false, SortOrder = 80 });
            await modSvc.PublishModuleAsync(tktMod.Id);
            await GrantDefaultModulePermissionsAsync(db, tktMod.Id, rolesMap);

            var tkts = new[]
            {
                new Dictionary<string, string?> { ["subject"] = "SSO callback mismatch on staging", ["customer"] = PickCust(0), ["assigned_to"] = PickEmp(0), ["priority"] = "Critical", ["channel"] = "Slack", ["status"] = "In Progress", ["description"] = "Redirect URI differs on staging subdomain." },
                new Dictionary<string, string?> { ["subject"] = "CSV import encoding issue for accents", ["customer"] = PickCust(1), ["assigned_to"] = PickEmp(6), ["priority"] = "High", ["channel"] = "Email", ["status"] = "Open", ["description"] = "Latin-1 CSV exported from legacy ERP." },
                new Dictionary<string, string?> { ["subject"] = "Requesting Viewer role for CFO", ["customer"] = PickCust(5), ["assigned_to"] = PickEmp(5), ["priority"] = "Low", ["channel"] = "Web Form", ["status"] = "Resolved", ["description"] = "Read-only dashboard access granted." },
                new Dictionary<string, string?> { ["subject"] = "Scheduled post timezone confirmation", ["customer"] = PickCust(2), ["assigned_to"] = PickEmp(1), ["priority"] = "Medium", ["channel"] = "Email", ["status"] = "Waiting", ["description"] = "Confirming UTC vs CST display." },
                new Dictionary<string, string?> { ["subject"] = "Add custom logo to email templates", ["customer"] = PickCust(3), ["assigned_to"] = PickEmp(3), ["priority"] = "Low", ["channel"] = "Email", ["status"] = "Closed", ["description"] = "Branding asset uploaded." },
                new Dictionary<string, string?> { ["subject"] = "API rate limit increase for sync job", ["customer"] = PickCust(4), ["assigned_to"] = PickEmp(10), ["priority"] = "High", ["channel"] = "Slack", ["status"] = "Open", ["description"] = "Bulk nightly catalog import hits 120 rpm." },
                new Dictionary<string, string?> { ["subject"] = "Invoice PDF export inquiry", ["customer"] = PickCust(5), ["assigned_to"] = PickEmp(5), ["priority"] = "Medium", ["channel"] = "Phone", ["status"] = "In Progress", ["description"] = "Interested in custom invoice template." },
                new Dictionary<string, string?> { ["subject"] = "Media upload rejects WebP file", ["customer"] = PickCust(6), ["assigned_to"] = PickEmp(0), ["priority"] = "Medium", ["channel"] = "Web Form", ["status"] = "Resolved", ["description"] = "File actually had .png extension." }
            };
            foreach (var t in tkts) await recSvc.CreateRecordAsync("support-tickets", t);
        }

        // 9. Additional Forms
        if (!await db.FormDefinitions.AnyAsync(f => f.Slug == "demo-request"))
        {
            await formSvc.SaveFormAsync(new FormDefinitionDto
            {
                Name = "Request a Product Demo",
                Slug = "demo-request",
                Description = "Book a personalized walkthrough of CMS Studio's Dynamic Module Builder.",
                SubmitButtonText = "Book Demo",
                SuccessMessage = "Thanks! Our solutions team will send calendar times shortly.",
                TargetModuleId = leadMod.Id,
                IsPublished = true,
                EnableHoneypot = true,
                Fields =
                [
                    new FormFieldDto { Name = "lead_name", Label = "Your Name", FieldType = DynamicFieldType.Text, IsRequired = true, TargetModuleFieldName = "lead_name" },
                    new FormFieldDto { Name = "email", Label = "Business Email", FieldType = DynamicFieldType.Email, IsRequired = true, TargetModuleFieldName = "email" },
                    new FormFieldDto { Name = "phone", Label = "Phone Number", FieldType = DynamicFieldType.Phone, TargetModuleFieldName = "phone" },
                    new FormFieldDto { Name = "notes", Label = "Modules You Want to Build", FieldType = DynamicFieldType.Textarea, TargetModuleFieldName = "notes" }
                ]
            });
        }

        if (!await db.FormDefinitions.AnyAsync(f => f.Slug == "support-request"))
        {
            await formSvc.SaveFormAsync(new FormDefinitionDto
            {
                Name = "Submit Support Ticket",
                Slug = "support-request",
                Description = "Need help? Submissions automatically open a ticket inside Support Tickets.",
                SubmitButtonText = "Open Ticket",
                SuccessMessage = "Ticket submitted! Our engineering desk has been notified.",
                TargetModuleId = tktMod.Id,
                IsPublished = true,
                EnableHoneypot = true,
                Fields =
                [
                    new FormFieldDto { Name = "subject", Label = "Subject", FieldType = DynamicFieldType.Text, IsRequired = true, TargetModuleFieldName = "subject" },
                    new FormFieldDto { Name = "priority", Label = "Priority", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Low,Medium,High,Critical", IsRequired = true, TargetModuleFieldName = "priority" },
                    new FormFieldDto { Name = "description", Label = "Issue Details", FieldType = DynamicFieldType.Textarea, IsRequired = true, TargetModuleFieldName = "description" }
                ]
            });
        }

        // 10. Additional Workflows
        if (!await db.Workflows.AnyAsync(w => w.Name == "High-Value Deal Alert"))
        {
            await wfSvc.SaveWorkflowAsync(new WorkflowDto
            {
                Name = "High-Value Deal Alert",
                Description = "Notify leadership when any lead exceeds $50,000 estimated value.",
                DynamicModuleId = leadMod.Id,
                TriggerType = WorkflowTriggerType.RecordCreated,
                IsActive = true,
                ConditionField = "deal_value",
                ConditionOperator = "GreaterThan",
                ConditionValue = "50000",
                ActionType = WorkflowActionType.CreateNotification,
                ActionConfigJson = """{"message":"High-value deal created: {title} ({number})"}"""
            });
        }

        if (!await db.Workflows.AnyAsync(w => w.Name == "Critical Ticket Escalation"))
        {
            await wfSvc.SaveWorkflowAsync(new WorkflowDto
            {
                Name = "Critical Ticket Escalation",
                Description = "Escalate Critical priority support tickets immediately to administrators.",
                DynamicModuleId = tktMod.Id,
                TriggerType = WorkflowTriggerType.RecordCreated,
                IsActive = true,
                ConditionField = "priority",
                ConditionOperator = "Equals",
                ConditionValue = "Critical",
                ActionType = WorkflowActionType.CreateNotification,
                ActionConfigJson = """{"message":"URGENT ticket raised: {title} ({number})"}"""
            });
        }

        // 11. Additional Reports
        if (!await db.ReportDefinitions.AnyAsync(r => r.Name == "Inventory Value by Category"))
        {
            await repSvc.SaveReportAsync(new ReportDefinitionDto
            {
                Name = "Inventory Value by Category",
                Description = "Total stock valuation computed from formula field.",
                DynamicModuleId = invMod.Id,
                GroupByFieldName = "category",
                MetricFieldName = "total_value",
                AggregateType = ReportAggregateType.Sum,
                ChartType = ReportChartType.Bar,
                ShowOnDashboard = true
            });
        }

        if (!await db.ReportDefinitions.AnyAsync(r => r.Name == "Invoices Total by Status"))
        {
            await repSvc.SaveReportAsync(new ReportDefinitionDto
            {
                Name = "Invoices Total by Status",
                Description = "Grand total invoiced grouped by payment status.",
                DynamicModuleId = billMod.Id,
                GroupByFieldName = "status",
                MetricFieldName = "grand_total",
                AggregateType = ReportAggregateType.Sum,
                ChartType = ReportChartType.Doughnut,
                ShowOnDashboard = true
            });
        }

        if (!await db.ReportDefinitions.AnyAsync(r => r.Name == "Support Tickets by Priority"))
        {
            await repSvc.SaveReportAsync(new ReportDefinitionDto
            {
                Name = "Support Tickets by Priority",
                Description = "Active ticket distribution across priority tiers.",
                DynamicModuleId = tktMod.Id,
                GroupByFieldName = "priority",
                AggregateType = ReportAggregateType.Count,
                ChartType = ReportChartType.Pie,
                ShowOnDashboard = false
            });
        }

        // 12. Seed Application Template Gallery packages from templates/*/template.json
        var tplSvc = sp.GetRequiredService<ITemplateService>();
        var candidateRoots = new[]
        {
            Path.Combine(Directory.GetCurrentDirectory(), "templates"),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "templates"))
        };
        var templatesDir = candidateRoots.FirstOrDefault(Directory.Exists);
        if (templatesDir is not null)
        {
            foreach (var file in Directory.GetFiles(templatesDir, "template.json", SearchOption.AllDirectories))
            {
                var json = await File.ReadAllTextAsync(file);
                await tplSvc.ImportTemplateAsync(json, isSystem: true);
            }
        }

        // 13. Seed Default Custom Dashboards (Executive Overview & Sales Pipeline)
        if (!await db.UserDashboards.AnyAsync())
        {
            var adminUser = await userManager.FindByEmailAsync("admin@cmsstudio.local");
            var ownerId = adminUser?.Id ?? "system";
            var ownerName = adminUser?.FullName ?? "Studio Administrator";

            var execDash = new UserDashboard
            {
                Name = "Executive Overview",
                Description = "Shared cross-module KPIs, revenue, headcount, and live activity feed.",
                OwnerId = ownerId,
                OwnerName = ownerName,
                IsShared = true,
                IsDefault = true,
                DateRangeDays = 30
            };
            db.UserDashboards.Add(execDash);
            await db.SaveChangesAsync();

            db.UserDashboardWidgets.AddRange(
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Total CRM Records", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.AllRecords, ColumnSpan = 3, SortOrder = 10, ColorHex = "#2563eb" },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Published Pages", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.CmsPages, ColumnSpan = 3, SortOrder = 20, ColorHex = "#10b981" },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Total Invoice Value", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = billMod.Id, MetricFieldName = "grand_total", AggregateType = ReportAggregateType.Sum, ColumnSpan = 3, SortOrder = 30, ColorHex = "#8b5cf6" },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Pipeline Value", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = leadMod.Id, MetricFieldName = "deal_value", AggregateType = ReportAggregateType.Sum, ColumnSpan = 3, SortOrder = 40, ColorHex = "#f59e0b" },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Records by Module", WidgetKind = DashboardWidgetKind.BarChart, DataSource = DashboardDataSource.AllRecords, ColumnSpan = 6, SortOrder = 50, ColorHex = "#2563eb" },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Invoices by Status", WidgetKind = DashboardWidgetKind.DoughnutChart, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = billMod.Id, GroupByFieldName = "status", MetricFieldName = "grand_total", AggregateType = ReportAggregateType.Sum, ColumnSpan = 6, SortOrder = 60, ColorHex = "#0ea5e9" },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Recent Support Tickets", WidgetKind = DashboardWidgetKind.RecentRecords, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = tktMod.Id, ColumnSpan = 6, SortOrder = 70, MaxItems = 5 },
                new UserDashboardWidget { UserDashboardId = execDash.Id, Title = "Live Activity Stream", WidgetKind = DashboardWidgetKind.RecentActivity, DataSource = DashboardDataSource.Activities, ColumnSpan = 6, SortOrder = 80, MaxItems = 6 }
            );
            await db.SaveChangesAsync();

            var salesDash = new UserDashboard
            {
                Name = "Sales & Pipeline",
                Description = "Leads pipeline breakdown, sources, and deal value tracking.",
                OwnerId = ownerId,
                OwnerName = ownerName,
                IsShared = true,
                SharedRolesCsv = $"{AppRoles.CrmManager},{AppRoles.Administrator},{AppRoles.SuperAdmin}",
                DateRangeDays = 90
            };
            db.UserDashboards.Add(salesDash);
            await db.SaveChangesAsync();

            db.UserDashboardWidgets.AddRange(
                new UserDashboardWidget { UserDashboardId = salesDash.Id, Title = "Total Leads", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = leadMod.Id, AggregateType = ReportAggregateType.Count, ColumnSpan = 4, SortOrder = 10, ColorHex = "#2563eb" },
                new UserDashboardWidget { UserDashboardId = salesDash.Id, Title = "Avg Deal Value", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = leadMod.Id, MetricFieldName = "deal_value", AggregateType = ReportAggregateType.Average, ColumnSpan = 4, SortOrder = 20, ColorHex = "#10b981" },
                new UserDashboardWidget { UserDashboardId = salesDash.Id, Title = "Total Pipeline", WidgetKind = DashboardWidgetKind.KpiCard, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = leadMod.Id, MetricFieldName = "deal_value", AggregateType = ReportAggregateType.Sum, ColumnSpan = 4, SortOrder = 30, ColorHex = "#f59e0b" },
                new UserDashboardWidget { UserDashboardId = salesDash.Id, Title = "Leads by Stage", WidgetKind = DashboardWidgetKind.BarChart, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = leadMod.Id, GroupByFieldName = "status", MetricFieldName = "deal_value", AggregateType = ReportAggregateType.Sum, ColumnSpan = 6, SortOrder = 40, ColorHex = "#2563eb" },
                new UserDashboardWidget { UserDashboardId = salesDash.Id, Title = "Leads by Source", WidgetKind = DashboardWidgetKind.PieChart, DataSource = DashboardDataSource.DynamicModule, DynamicModuleId = leadMod.Id, GroupByFieldName = "source", AggregateType = ReportAggregateType.Count, ColumnSpan = 6, SortOrder = 50, ColorHex = "#0ea5e9" }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task GrantDefaultModulePermissionsAsync(
        ApplicationDbContext db,
        Guid moduleId,
        Dictionary<string, ApplicationRole> rolesMap)
    {
        if (await db.ModulePermissions.AnyAsync(mp => mp.DynamicModuleId == moduleId))
            return;

        db.ModulePermissions.AddRange(
            new ModulePermission { DynamicModuleId = moduleId, RoleId = rolesMap[AppRoles.CrmManager].Id, CanView = true, CanCreate = true, CanEdit = true, CanDelete = true, CanExport = true, CanImport = true, RecordScope = RecordAccessScope.All },
            new ModulePermission { DynamicModuleId = moduleId, RoleId = rolesMap[AppRoles.Employee].Id, CanView = true, CanCreate = true, CanEdit = true, CanDelete = false, CanExport = false, CanImport = false, RecordScope = RecordAccessScope.Own },
            new ModulePermission { DynamicModuleId = moduleId, RoleId = rolesMap[AppRoles.Viewer].Id, CanView = true, CanCreate = false, CanEdit = false, CanDelete = false, CanExport = false, CanImport = false, RecordScope = RecordAccessScope.All }
        );
        await db.SaveChangesAsync();
    }
}
