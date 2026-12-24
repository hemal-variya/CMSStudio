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
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CMSStudio.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IHostEnvironment environment)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var roleManager = sp.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var config = sp.GetRequiredService<IConfiguration>();

        if (db.Database.IsSqlServer())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }

        // 1. Default Tenant
        if (!await db.Tenants.AnyAsync())
        {
            db.Tenants.Add(new Tenant
            {
                Id = AuditableEntity.DefaultTenantId,
                Name = "Default Workspace",
                Slug = "default",
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        // 2. Permissions Catalog
        var existingPerms = await db.Permissions.ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase);
        foreach (var (code, name, category) in AppPermissions.Catalog)
        {
            if (!existingPerms.ContainsKey(code))
            {
                var p = new Permission { Code = code, Name = name, Category = category };
                db.Permissions.Add(p);
                existingPerms[code] = p;
            }
        }
        await db.SaveChangesAsync();

        // 3. Roles + RolePermissions
        var roleDescriptions = new Dictionary<string, string>
        {
            [AppRoles.SuperAdmin] = "Full unrestricted access across CMS, CRM Builder, and Security.",
            [AppRoles.Administrator] = "Manage content, modules, users, workflows, and settings.",
            [AppRoles.Editor] = "Create, edit, and publish CMS pages, blog posts, menus, and media.",
            [AppRoles.CrmManager] = "Manage dynamic CRM records, imports/exports, forms, and reports.",
            [AppRoles.Employee] = "View and update assigned CRM records and dashboard.",
            [AppRoles.Viewer] = "Read-only access to dashboard, content, and authorized records."
        };

        var rolesMap = new Dictionary<string, ApplicationRole>();
        foreach (var roleName in AppRoles.All)
        {
            var role = await roleManager.FindByNameAsync(roleName);
            if (role is null)
            {
                role = new ApplicationRole
                {
                    Name = roleName,
                    Description = roleDescriptions.GetValueOrDefault(roleName),
                    IsSystem = true
                };
                await roleManager.CreateAsync(role);
            }
            rolesMap[roleName] = role;
        }

        await EnsureRolePermissionsAsync(db, rolesMap[AppRoles.SuperAdmin].Id, existingPerms.Values.Select(p => p.Id));
        await EnsureRolePermissionsAsync(db, rolesMap[AppRoles.Administrator].Id, existingPerms.Values.Select(p => p.Id));
        await EnsureRolePermissionsAsync(db, rolesMap[AppRoles.Editor].Id, existingPerms.Values
            .Where(p => p.Code == AppPermissions.DashboardView || p.Code.StartsWith("cms."))
            .Select(p => p.Id));
        await EnsureRolePermissionsAsync(db, rolesMap[AppRoles.CrmManager].Id, existingPerms.Values
            .Where(p => p.Code == AppPermissions.DashboardView || p.Code.StartsWith("crm.records.") || p.Code == AppPermissions.ModulesView || p.Code.StartsWith("platform."))
            .Select(p => p.Id));
        await EnsureRolePermissionsAsync(db, rolesMap[AppRoles.Employee].Id, existingPerms.Values
            .Where(p => p.Code is AppPermissions.DashboardView or AppPermissions.RecordsView or AppPermissions.RecordsCreate or AppPermissions.RecordsEdit)
            .Select(p => p.Id));
        await EnsureRolePermissionsAsync(db, rolesMap[AppRoles.Viewer].Id, existingPerms.Values
            .Where(p => p.Code is AppPermissions.DashboardView or AppPermissions.PagesView or AppPermissions.PostsView or AppPermissions.MediaView or AppPermissions.RecordsView or AppPermissions.ReportsView)
            .Select(p => p.Id));

        // 4. Development-only Admin User & Demo Seed Data
        if (environment.IsDevelopment())
        {
            var adminEmail = config["Seed:AdminEmail"] ?? "admin@cmsstudio.local";
            var adminPassword = config["Seed:AdminPassword"] ?? "Admin@12345!";
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin is null)
            {
                admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    EmailConfirmed = true,
                    FullName = "Studio Administrator",
                    JobTitle = "Platform Architect",
                    IsActive = true
                };
                var res = await userManager.CreateAsync(admin, adminPassword);
                if (res.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, AppRoles.SuperAdmin);
                    logger.LogInformation("Seeded development administrator: {Email}", adminEmail);
                }
            }

            await SeedSettingsAndTemplatesAsync(db);
            await SeedCmsContentAsync(db);
            await SeedDynamicModulesAsync(db, sp, rolesMap);
            await ExtendedDemoSeeder.SeedAsync(db, sp, userManager, rolesMap);
        }
        else
        {
            await SeedSettingsAndTemplatesAsync(db);
        }
    }

    private static async Task EnsureRolePermissionsAsync(ApplicationDbContext db, string roleId, IEnumerable<Guid> permIds)
    {
        var existing = await db.RolePermissions.Where(rp => rp.RoleId == roleId).Select(rp => rp.PermissionId).ToHashSetAsync();
        foreach (var pid in permIds)
        {
            if (!existing.Contains(pid))
                db.RolePermissions.Add(new RolePermission { RoleId = roleId, PermissionId = pid });
        }
        await db.SaveChangesAsync();
    }

    private static async Task SeedSettingsAndTemplatesAsync(ApplicationDbContext db)
    {
        if (!await db.AppSettings.AnyAsync())
        {
            db.AppSettings.AddRange(
                new AppSetting { Key = "Site:Name", Value = "CMS Studio", Category = "General", Description = "Application display name shown across admin and public site." },
                new AppSetting { Key = "Site:Tagline", Value = "One Platform. Unlimited Modules. Complete Content Control.", Category = "General", Description = "Site tagline for SEO and header." },
                new AppSetting { Key = "Site:CompanyName", Value = "CMS Studio Inc.", Category = "Branding", Description = "Organization name for footer and emails." },
                new AppSetting { Key = "Site:TimeZone", Value = "UTC", Category = "Localization", Description = "Default application time zone." },
                new AppSetting { Key = "Smtp:Host", Value = "", Category = "Email", Description = "SMTP server hostname." },
                new AppSetting { Key = "Smtp:Port", Value = "587", Category = "Email", Description = "SMTP port (587 for TLS)." },
                new AppSetting { Key = "Smtp:Username", Value = "", Category = "Email", Description = "SMTP username." },
                new AppSetting { Key = "Smtp:Password", Value = "", Category = "Email", IsSecret = true, Description = "SMTP password (never displayed back)." },
                new AppSetting { Key = "Smtp:FromAddress", Value = "noreply@cmsstudio.local", Category = "Email", Description = "Default sender address." },
                new AppSetting { Key = "Smtp:EnableSsl", Value = "true", Category = "Email", Description = "Enable TLS/SSL for SMTP." }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.EmailTemplates.AnyAsync())
        {
            db.EmailTemplates.AddRange(
                new EmailTemplate
                {
                    Code = "welcome-user",
                    Name = "Welcome User",
                    Subject = "Welcome to CMS Studio",
                    BodyHtml = "<h2>Welcome, {{FullName}}!</h2><p>Your CMS Studio account is now active.</p>"
                },
                new EmailTemplate
                {
                    Code = "lead-assigned",
                    Name = "Lead Assigned",
                    Subject = "New Lead Assigned: {{Title}}",
                    BodyHtml = "<p>A new lead <strong>{{Title}}</strong> has been assigned to you in CMS Studio.</p>"
                }
            );
            await db.SaveChangesAsync();
        }

        if (!await db.DashboardWidgets.AnyAsync())
        {
            db.DashboardWidgets.AddRange(
                new DashboardWidget { Title = "Published Pages", WidgetKey = "published-pages", WidgetType = "Metric", ColumnSpan = 3, SortOrder = 1 },
                new DashboardWidget { Title = "Blog Posts", WidgetKey = "total-posts", WidgetType = "Metric", ColumnSpan = 3, SortOrder = 2 },
                new DashboardWidget { Title = "Dynamic Modules", WidgetKey = "published-modules", WidgetType = "Metric", ColumnSpan = 3, SortOrder = 3 },
                new DashboardWidget { Title = "CRM Records", WidgetKey = "total-records", WidgetType = "Metric", ColumnSpan = 3, SortOrder = 4 }
            );
            await db.SaveChangesAsync();
        }
    }

    private static async Task SeedCmsContentAsync(ApplicationDbContext db)
    {
        if (await db.Pages.AnyAsync()) return;

        var homePage = new Page
        {
            Title = "One Platform. Unlimited Modules. Complete Content Control.",
            Slug = "home",
            Summary = "Combine an enterprise Content Management System with a no-code Dynamic CRM Module Builder powered by ASP.NET Core 10.",
            ContentHtml = """
                <div class="row g-4 py-2">
                  <div class="col-md-4">
                    <div class="p-4 border rounded-4 h-100 bg-white shadow-sm">
                      <h5 class="fw-bold mb-2">Metadata-Driven CRM</h5>
                      <p class="text-muted mb-0">Create custom modules like Employees, Projects, Properties, or Inventory and publish working CRUD screens and sidebar links instantly — zero code required.</p>
                    </div>
                  </div>
                  <div class="col-md-4">
                    <div class="p-4 border rounded-4 h-100 bg-white shadow-sm">
                      <h5 class="fw-bold mb-2">Enterprise CMS</h5>
                      <p class="text-muted mb-0">Manage website pages, revision histories, scheduled publishing, blogs, categories, tags, dynamic menus, SEO metadata, and validated media uploads.</p>
                    </div>
                  </div>
                  <div class="col-md-4">
                    <div class="p-4 border rounded-4 h-100 bg-white shadow-sm">
                      <h5 class="fw-bold mb-2">Built for Scale &amp; SaaS</h5>
                      <p class="text-muted mb-0">Clean Architecture, EF Core 10, tenant-scoped query filters, RBAC + module permissions, JWT REST API, workflows, forms, reports, and immutable audit trails.</p>
                    </div>
                  </div>
                </div>
                """,
            Status = ContentStatus.Published,
            IsHomePage = true,
            SortOrder = 1,
            AuthorName = "Studio Administrator",
            PublishedAt = DateTimeOffset.UtcNow,
            MetaTitle = "CMS Studio — Enterprise CMS & No-Code Dynamic CRM",
            MetaDescription = "One Platform. Unlimited Modules. Complete Content Control."
        };

        var aboutPage = new Page
        {
            Title = "About CMS Studio",
            Slug = "about",
            Summary = "Learn how CMS Studio unifies web content management and dynamic business data modeling.",
            ContentHtml = """
                <p class="lead">CMS Studio is built as a modular, extensible foundation for teams that outgrow static CMS tools.</p>
                <p>Instead of scattering spreadsheets across email threads or scaffolding boilerplate controllers for every new entity, administrators define modules, typed fields, validations, relationships, and permissions in metadata. The platform safely validates every value server-side and immediately generates list views, forms, detail pages, CSV import/export, and REST endpoints.</p>
                """,
            Status = ContentStatus.Published,
            SortOrder = 2,
            AuthorName = "Studio Administrator",
            PublishedAt = DateTimeOffset.UtcNow,
            MetaTitle = "About — CMS Studio"
        };

        var servicesPage = new Page
        {
            Title = "Platform Capabilities",
            Slug = "capabilities",
            Summary = "Everything included in the CMS Studio core platform.",
            ContentHtml = """
                <ul>
                  <li><strong>Dynamic Module Builder:</strong> 22 field types including Lookup, Relationship, Formula, Auto-Number, Currency, Dropdown, and Rich Text.</li>
                  <li><strong>Dynamic CRUD Engine:</strong> Search, sorting, filtering, pagination, bulk actions, CSV import/export, attachments, and change history.</li>
                  <li><strong>Workflows &amp; Forms:</strong> Public forms with honeypot protection that automatically write into CRM modules and trigger notifications.</li>
                  <li><strong>Reports &amp; Analytics:</strong> Safe grouped aggregations with interactive Chart.js visualizations and CSV exports.</li>
                </ul>
                """,
            Status = ContentStatus.Published,
            SortOrder = 3,
            AuthorName = "Studio Administrator",
            PublishedAt = DateTimeOffset.UtcNow,
            MetaTitle = "Capabilities — CMS Studio"
        };

        var draftRoadmap = new Page
        {
            Title = "Q1 Product Roadmap (Internal Draft)",
            Slug = "q1-roadmap-draft",
            Summary = "Draft page that must never appear on the public website.",
            ContentHtml = "<p>Internal planning notes — unpublished draft.</p>",
            Status = ContentStatus.Draft,
            SortOrder = 9,
            AuthorName = "Studio Administrator"
        };

        db.Pages.AddRange(homePage, aboutPage, servicesPage, draftRoadmap);

        var catProduct = new Category { Name = "Product Updates", Slug = "product-updates", Description = "New releases and capabilities." };
        var catArch = new Category { Name = "Architecture", Slug = "architecture", Description = "Engineering deep dives." };
        var catGuides = new Category { Name = "Guides", Slug = "guides", Description = "How-to tutorials for administrators." };
        db.Categories.AddRange(catProduct, catArch, catGuides);

        var tagDotnet = new Tag { Name = ".NET 10", Slug = "dotnet-10" };
        var tagCrm = new Tag { Name = "Dynamic CRM", Slug = "dynamic-crm" };
        var tagCms = new Tag { Name = "CMS", Slug = "cms" };
        var tagSecurity = new Tag { Name = "Security", Slug = "security" };
        db.Tags.AddRange(tagDotnet, tagCrm, tagCms, tagSecurity);

        var post1 = new Post
        {
            Title = "Designing a Metadata-Driven CRM Engine in .NET 10",
            Slug = "metadata-driven-crm-dotnet-10",
            Excerpt = "Why typed record storage outperforms dynamic SQL table creation for multi-tenant SaaS platforms.",
            ContentHtml = "<p>Creating a physical SQL table every time an administrator adds a module sounds tempting until you face schema drift, backups, migrations, and tenant isolation. CMS Studio stores module schemas in <code>DynamicModules</code> and <code>DynamicFields</code> while persisting strongly typed values across indexed columns in <code>DynamicRecordValues</code>.</p><p>Combined with strict server-side validation, parameterized LINQ querying, and an expression-safe arithmetic evaluator for formula fields, teams get agility without sacrificing safety.</p>",
            Category = catArch,
            Status = ContentStatus.Published,
            AuthorName = "Studio Administrator",
            PublishedAt = DateTimeOffset.UtcNow.AddDays(-5),
            MetaTitle = "Metadata-Driven CRM Architecture in .NET 10"
        };
        var post2 = new Post
        {
            Title = "Build Your First Custom Module in Under Two Minutes",
            Slug = "build-first-custom-module",
            Excerpt = "A walkthrough of creating, configuring, publishing, and importing CSV data into a custom module.",
            ContentHtml = "<p>Open <strong>Module Builder</strong> from the sidebar, click <em>New Module</em>, enter a name such as <strong>Assets</strong> or <strong>Properties</strong>, and add the fields you need — text, currency, dates, dropdowns, or lookups to existing modules.</p><p>Click <strong>Publish</strong> and CMS Studio immediately adds the module to the sidebar navigation with full CRUD screens, search, filtering, history, and CSV import/export.</p>",
            Category = catGuides,
            Status = ContentStatus.Published,
            AuthorName = "Studio Administrator",
            PublishedAt = DateTimeOffset.UtcNow.AddDays(-2)
        };
        var post3 = new Post
        {
            Title = "Security by Default: Magic-Byte Uploads, CSV Injection & RBAC",
            Slug = "security-by-default-cms-studio",
            Excerpt = "Key security controls built into every CMS Studio endpoint and workflow.",
            ContentHtml = "<p>Enterprise platforms must never trust user input — whether it arrives as a file upload, CSV cell, query sort parameter, or formula expression. CMS Studio validates file signatures, neutralizes CSV formula injection (CWE-1236), enforces server-side permission policies, and records immutable audit trails for every change.</p>",
            Category = catProduct,
            Status = ContentStatus.Published,
            AuthorName = "Studio Administrator",
            PublishedAt = DateTimeOffset.UtcNow.AddDays(-1)
        };

        db.Posts.AddRange(post1, post2, post3);
        await db.SaveChangesAsync();

        db.PostTags.AddRange(
            new PostTag { PostId = post1.Id, TagId = tagDotnet.Id },
            new PostTag { PostId = post1.Id, TagId = tagCrm.Id },
            new PostTag { PostId = post2.Id, TagId = tagCrm.Id },
            new PostTag { PostId = post2.Id, TagId = tagCms.Id },
            new PostTag { PostId = post3.Id, TagId = tagSecurity.Id }
        );

        var headerMenu = new Menu { Name = "Primary Navigation", Code = "header", Location = MenuLocation.Header, IsActive = true };
        var footerMenu = new Menu { Name = "Footer Links", Code = "footer", Location = MenuLocation.Footer, IsActive = true };
        db.Menus.AddRange(headerMenu, footerMenu);
        await db.SaveChangesAsync();

        db.MenuItems.AddRange(
            new MenuItem { MenuId = headerMenu.Id, Title = "Home", Url = "/", SortOrder = 1, IsEnabled = true },
            new MenuItem { MenuId = headerMenu.Id, Title = "About", PageId = aboutPage.Id, SortOrder = 2, IsEnabled = true },
            new MenuItem { MenuId = headerMenu.Id, Title = "Capabilities", PageId = servicesPage.Id, SortOrder = 3, IsEnabled = true },
            new MenuItem { MenuId = headerMenu.Id, Title = "Blog", Url = "/blog", SortOrder = 4, IsEnabled = true },
            new MenuItem { MenuId = headerMenu.Id, Title = "Contact", Url = "/forms/contact-us", SortOrder = 5, IsEnabled = true },
            new MenuItem { MenuId = footerMenu.Id, Title = "About", PageId = aboutPage.Id, SortOrder = 1, IsEnabled = true },
            new MenuItem { MenuId = footerMenu.Id, Title = "Blog", Url = "/blog", SortOrder = 2, IsEnabled = true },
            new MenuItem { MenuId = footerMenu.Id, Title = "Contact Form", Url = "/forms/contact-us", SortOrder = 3, IsEnabled = true }
        );

        await db.SaveChangesAsync();
    }

    private static async Task SeedDynamicModulesAsync(ApplicationDbContext db, IServiceProvider sp, Dictionary<string, ApplicationRole> rolesMap)
    {
        if (await db.DynamicModules.AnyAsync()) return;

        var modSvc = sp.GetRequiredService<IDynamicModuleService>();
        var recSvc = sp.GetRequiredService<IDynamicRecordService>();
        var formSvc = sp.GetRequiredService<IFormService>();
        var wfSvc = sp.GetRequiredService<IWorkflowService>();
        var repSvc = sp.GetRequiredService<IReportService>();

        // 1. Employees
        var empMod = (await modSvc.SaveModuleAsync(new()
        {
            Name = "Employee", DisplayName = "Employee", PluralName = "Employees", Slug = "employees",
            Description = "Manage team directory, departments, joining dates, and compensation.",
            Icon = "bi-people", NavigationGroup = "CRM Modules", SortOrder = 10, AutoNumberPrefix = "EMP-"
        })).Value!;

        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "employee_code", Label = "Employee Code", FieldType = DynamicFieldType.AutoNumber, AutoNumberPrefix = "EMP-", IsReadOnly = true, ShowInGrid = true, SortOrder = 10 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "name", Label = "Full Name", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, IsSearchable = true, SortOrder = 20 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "email", Label = "Email", FieldType = DynamicFieldType.Email, IsRequired = true, IsUnique = true, ShowInGrid = true, SortOrder = 30 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "phone", Label = "Phone", FieldType = DynamicFieldType.Phone, ShowInGrid = true, SortOrder = 40 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "department", Label = "Department", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Engineering,Product,Sales,Marketing,Operations,HR", IsFilterable = true, ShowInGrid = true, SortOrder = 50 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "joining_date", Label = "Joining Date", FieldType = DynamicFieldType.Date, ShowInGrid = true, SortOrder = 60 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "salary", Label = "Salary", FieldType = DynamicFieldType.Currency, MinValue = 0, ShowInGrid = true, SortOrder = 70 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = empMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Active,On Leave,Inactive", DefaultValue = "Active", IsFilterable = true, ShowInGrid = true, SortOrder = 80 });
        await modSvc.PublishModuleAsync(empMod.Id);

        // 2. Customers
        var custMod = (await modSvc.SaveModuleAsync(new()
        {
            Name = "Customer", DisplayName = "Customer", PluralName = "Customers", Slug = "customers",
            Description = "Track client organizations, primary contacts, and account status.",
            Icon = "bi-building", NavigationGroup = "CRM Modules", SortOrder = 20, AutoNumberPrefix = "CUS-"
        })).Value!;

        await modSvc.SaveFieldAsync(new() { DynamicModuleId = custMod.Id, Name = "customer_name", Label = "Customer Name", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 10 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = custMod.Id, Name = "company", Label = "Company", FieldType = DynamicFieldType.Text, IsRequired = true, ShowInGrid = true, SortOrder = 20 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = custMod.Id, Name = "email", Label = "Email", FieldType = DynamicFieldType.Email, IsRequired = true, ShowInGrid = true, SortOrder = 30 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = custMod.Id, Name = "phone", Label = "Phone", FieldType = DynamicFieldType.Phone, ShowInGrid = true, SortOrder = 40 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = custMod.Id, Name = "address", Label = "Address", FieldType = DynamicFieldType.Textarea, ColumnSpan = 12, ShowInGrid = false, SortOrder = 50 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = custMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Active,Prospect,Churned", DefaultValue = "Active", IsFilterable = true, ShowInGrid = true, SortOrder = 60 });
        await modSvc.PublishModuleAsync(custMod.Id);

        // 3. Projects (linked to Customers & Employees!)
        var projMod = (await modSvc.SaveModuleAsync(new()
        {
            Name = "Project", DisplayName = "Project", PluralName = "Projects", Slug = "projects",
            Description = "Delivery tracking linked to Customer accounts and Project Managers.",
            Icon = "bi-kanban", NavigationGroup = "CRM Modules", SortOrder = 30, AutoNumberPrefix = "PRJ-"
        })).Value!;

        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "project_name", Label = "Project Name", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 10 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "customer", Label = "Customer", FieldType = DynamicFieldType.Relation, TargetModuleId = custMod.Id, IsRequired = true, IsFilterable = true, ShowInGrid = true, SortOrder = 20 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "project_manager", Label = "Project Manager", FieldType = DynamicFieldType.Lookup, TargetModuleId = empMod.Id, ShowInGrid = true, SortOrder = 30 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "start_date", Label = "Start Date", FieldType = DynamicFieldType.Date, ShowInGrid = true, SortOrder = 40 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "end_date", Label = "End Date", FieldType = DynamicFieldType.Date, ShowInGrid = true, SortOrder = 50 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "budget", Label = "Budget", FieldType = DynamicFieldType.Currency, MinValue = 0, ShowInGrid = true, SortOrder = 60 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = projMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Planning,In Progress,On Hold,Completed", DefaultValue = "Planning", IsFilterable = true, ShowInGrid = true, SortOrder = 70 });
        await modSvc.PublishModuleAsync(projMod.Id);

        // 4. Leads (linked to Employees!)
        var leadMod = (await modSvc.SaveModuleAsync(new()
        {
            Name = "Lead", DisplayName = "Lead", PluralName = "Leads", Slug = "leads",
            Description = "Sales pipeline capturing inbound website leads and deals.",
            Icon = "bi-funnel", NavigationGroup = "CRM Modules", SortOrder = 40, AutoNumberPrefix = "LED-"
        })).Value!;

        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "lead_name", Label = "Lead Name", FieldType = DynamicFieldType.Text, IsRequired = true, IsPrimaryTitle = true, ShowInGrid = true, SortOrder = 10 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "email", Label = "Email", FieldType = DynamicFieldType.Email, IsRequired = true, ShowInGrid = true, SortOrder = 20 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "phone", Label = "Phone", FieldType = DynamicFieldType.Phone, ShowInGrid = true, SortOrder = 30 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "source", Label = "Source", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "Website,Referral,LinkedIn,Cold Outreach,Event", DefaultValue = "Website", IsFilterable = true, ShowInGrid = true, SortOrder = 40 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "assigned_employee", Label = "Assigned Employee", FieldType = DynamicFieldType.Lookup, TargetModuleId = empMod.Id, ShowInGrid = true, SortOrder = 50 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "deal_value", Label = "Estimated Value", FieldType = DynamicFieldType.Currency, ShowInGrid = true, SortOrder = 60 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "status", Label = "Status", FieldType = DynamicFieldType.Dropdown, OptionsCsv = "New,Contacted,Qualified,Proposal,Won,Lost", DefaultValue = "New", IsFilterable = true, ShowInGrid = true, SortOrder = 70 });
        await modSvc.SaveFieldAsync(new() { DynamicModuleId = leadMod.Id, Name = "notes", Label = "Notes", FieldType = DynamicFieldType.Textarea, ColumnSpan = 12, ShowInGrid = false, SortOrder = 80 });
        await modSvc.PublishModuleAsync(leadMod.Id);

        // Seed Sample Records
        var emp1 = (await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?> { ["name"] = "Aarav Mehta", ["email"] = "aarav.mehta@cmsstudio.local", ["phone"] = "+1 555-0101", ["department"] = "Engineering", ["joining_date"] = "2024-03-15", ["salary"] = "112000", ["status"] = "Active" })).Value!;
        var emp2 = (await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?> { ["name"] = "Priya Nair", ["email"] = "priya.nair@cmsstudio.local", ["phone"] = "+1 555-0102", ["department"] = "Product", ["joining_date"] = "2024-06-01", ["salary"] = "105000", ["status"] = "Active" })).Value!;
        var emp3 = (await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?> { ["name"] = "Daniel Brooks", ["email"] = "daniel.brooks@cmsstudio.local", ["phone"] = "+1 555-0103", ["department"] = "Sales", ["joining_date"] = "2025-01-10", ["salary"] = "92000", ["status"] = "Active" })).Value!;
        await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?> { ["name"] = "Sofia Ramirez", ["email"] = "sofia.ramirez@cmsstudio.local", ["phone"] = "+1 555-0104", ["department"] = "Marketing", ["joining_date"] = "2025-04-20", ["salary"] = "84000", ["status"] = "Active" });
        await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?> { ["name"] = "Liam Carter", ["email"] = "liam.carter@cmsstudio.local", ["phone"] = "+1 555-0105", ["department"] = "Engineering", ["joining_date"] = "2025-08-01", ["salary"] = "98000", ["status"] = "On Leave" });
        await recSvc.CreateRecordAsync("employees", new Dictionary<string, string?> { ["name"] = "Neha Kapoor", ["email"] = "neha.kapoor@cmsstudio.local", ["phone"] = "+1 555-0106", ["department"] = "Operations", ["joining_date"] = "2023-11-12", ["salary"] = "89000", ["status"] = "Active" });

        var cus1 = (await recSvc.CreateRecordAsync("customers", new Dictionary<string, string?> { ["customer_name"] = "Maya Patel", ["company"] = "Northwind Digital", ["email"] = "maya@northwind.example", ["phone"] = "+1 555-0201", ["address"] = "420 Market St, San Francisco, CA", ["status"] = "Active" })).Value!;
        var cus2 = (await recSvc.CreateRecordAsync("customers", new Dictionary<string, string?> { ["customer_name"] = "Ethan Cole", ["company"] = "Vertex Logistics", ["email"] = "ethan@vertexlogistics.example", ["phone"] = "+1 555-0202", ["address"] = "88 Pine St, Seattle, WA", ["status"] = "Active" })).Value!;
        var cus3 = (await recSvc.CreateRecordAsync("customers", new Dictionary<string, string?> { ["customer_name"] = "Hannah Kim", ["company"] = "Solstice Health", ["email"] = "hannah@solsticehealth.example", ["phone"] = "+1 555-0203", ["address"] = "1500 Congress Ave, Austin, TX", ["status"] = "Prospect" })).Value!;

        await recSvc.CreateRecordAsync("projects", new Dictionary<string, string?> { ["project_name"] = "Customer Portal Redesign", ["customer"] = cus1.Id.ToString(), ["project_manager"] = emp2.Id.ToString(), ["start_date"] = "2026-09-01", ["end_date"] = "2027-01-31", ["budget"] = "85000", ["status"] = "In Progress" });
        await recSvc.CreateRecordAsync("projects", new Dictionary<string, string?> { ["project_name"] = "Fleet Operations Dashboard", ["customer"] = cus2.Id.ToString(), ["project_manager"] = emp1.Id.ToString(), ["start_date"] = "2026-10-15", ["end_date"] = "2027-03-30", ["budget"] = "120000", ["status"] = "In Progress" });
        await recSvc.CreateRecordAsync("projects", new Dictionary<string, string?> { ["project_name"] = "Patient Intake CMS Rollout", ["customer"] = cus3.Id.ToString(), ["project_manager"] = emp2.Id.ToString(), ["start_date"] = "2027-01-05", ["end_date"] = "2027-04-15", ["budget"] = "64000", ["status"] = "Planning" });
        await recSvc.CreateRecordAsync("projects", new Dictionary<string, string?> { ["project_name"] = "SEO Content Migration", ["customer"] = cus1.Id.ToString(), ["project_manager"] = emp1.Id.ToString(), ["start_date"] = "2026-05-01", ["end_date"] = "2026-08-15", ["budget"] = "32000", ["status"] = "Completed" });

        await wfSvc.SaveWorkflowAsync(new WorkflowDto
        {
            Name = "New Lead Alert",
            Description = "Automatically notify administrators whenever a new CRM lead is captured.",
            DynamicModuleId = leadMod.Id,
            TriggerType = WorkflowTriggerType.RecordCreated,
            IsActive = true,
            ActionType = WorkflowActionType.CreateNotification,
            ActionConfigJson = """{"message":"New lead captured: {title} ({number})"}"""
        });

        await recSvc.CreateRecordAsync("leads", new Dictionary<string, string?> { ["lead_name"] = "Apex Manufacturing Inquiry", ["email"] = "sales@apexmfg.example", ["phone"] = "+1 555-0301", ["source"] = "Website", ["assigned_employee"] = emp3.Id.ToString(), ["deal_value"] = "45000", ["status"] = "Qualified", ["notes"] = "Needs inventory + distributor portal." });
        await recSvc.CreateRecordAsync("leads", new Dictionary<string, string?> { ["lead_name"] = "BluePeak Realty CRM", ["email"] = "ops@bluepeak.example", ["phone"] = "+1 555-0302", ["source"] = "Referral", ["assigned_employee"] = emp3.Id.ToString(), ["deal_value"] = "72000", ["status"] = "Proposal", ["notes"] = "Multi-branch property listings." });
        await recSvc.CreateRecordAsync("leads", new Dictionary<string, string?> { ["lead_name"] = "Crestline Academy Website", ["email"] = "info@crestline.example", ["phone"] = "+1 555-0303", ["source"] = "LinkedIn", ["assigned_employee"] = emp3.Id.ToString(), ["deal_value"] = "28000", ["status"] = "New", ["notes"] = "Public site + student inquiries form." });
        await recSvc.CreateRecordAsync("leads", new Dictionary<string, string?> { ["lead_name"] = "Harborline Freight", ["email"] = "it@harborline.example", ["phone"] = "+1 555-0304", ["source"] = "Event", ["assigned_employee"] = emp3.Id.ToString(), ["deal_value"] = "95000", ["status"] = "Won", ["notes"] = "Contract signed for Q1 launch." });

        // Demo Public Contact Form wired directly into Leads module!
        await formSvc.SaveFormAsync(new FormDefinitionDto
        {
            Name = "Contact Us",
            Slug = "contact-us",
            Description = "Send us a message — submissions automatically appear in the Leads CRM module.",
            SubmitButtonText = "Send Inquiry",
            SuccessMessage = "Thank you! Our team received your inquiry and will respond shortly.",
            TargetModuleId = leadMod.Id,
            IsPublished = true,
            EnableHoneypot = true,
            Fields =
            [
                new FormFieldDto { Name = "lead_name", Label = "Full Name", FieldType = DynamicFieldType.Text, IsRequired = true, Placeholder = "Your name", TargetModuleFieldName = "lead_name" },
                new FormFieldDto { Name = "email", Label = "Work Email", FieldType = DynamicFieldType.Email, IsRequired = true, Placeholder = "you@company.com", TargetModuleFieldName = "email" },
                new FormFieldDto { Name = "phone", Label = "Phone", FieldType = DynamicFieldType.Phone, Placeholder = "+1 555-0100", TargetModuleFieldName = "phone" },
                new FormFieldDto { Name = "notes", Label = "How can we help?", FieldType = DynamicFieldType.Textarea, IsRequired = true, Placeholder = "Tell us about your project...", TargetModuleFieldName = "notes" }
            ]
        });

        // Demo Reports
        await repSvc.SaveReportAsync(new ReportDefinitionDto { Name = "Employees by Department", Description = "Headcount distribution across departments.", DynamicModuleId = empMod.Id, GroupByFieldName = "department", AggregateType = ReportAggregateType.Count, ChartType = ReportChartType.Doughnut, ShowOnDashboard = true });
        await repSvc.SaveReportAsync(new ReportDefinitionDto { Name = "Project Budget by Status", Description = "Total allocated budget grouped by project phase.", DynamicModuleId = projMod.Id, GroupByFieldName = "status", MetricFieldName = "budget", AggregateType = ReportAggregateType.Sum, ChartType = ReportChartType.Bar, ShowOnDashboard = true });
        await repSvc.SaveReportAsync(new ReportDefinitionDto { Name = "Leads by Pipeline Stage", Description = "Estimated deal value by lead status.", DynamicModuleId = leadMod.Id, GroupByFieldName = "status", MetricFieldName = "deal_value", AggregateType = ReportAggregateType.Sum, ChartType = ReportChartType.Bar, ShowOnDashboard = true });

        // Module Permissions for non-admin roles
        foreach (var mod in new[] { empMod, custMod, projMod, leadMod })
        {
            db.ModulePermissions.Add(new ModulePermission { DynamicModuleId = mod.Id, RoleId = rolesMap[AppRoles.CrmManager].Id, CanView = true, CanCreate = true, CanEdit = true, CanDelete = true, CanExport = true, CanImport = true, RecordScope = RecordAccessScope.All });
            db.ModulePermissions.Add(new ModulePermission { DynamicModuleId = mod.Id, RoleId = rolesMap[AppRoles.Employee].Id, CanView = true, CanCreate = true, CanEdit = true, CanDelete = false, CanExport = false, CanImport = false, RecordScope = RecordAccessScope.Own });
            db.ModulePermissions.Add(new ModulePermission { DynamicModuleId = mod.Id, RoleId = rolesMap[AppRoles.Viewer].Id, CanView = true, CanCreate = false, CanEdit = false, CanDelete = false, CanExport = false, CanImport = false, RecordScope = RecordAccessScope.All });
        }
        await db.SaveChangesAsync();
    }
}
