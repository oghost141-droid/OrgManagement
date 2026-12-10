using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using OrgManagement.Data;
using OrgManagement.Models;
using OrgManagement.ViewModels;

namespace OrgManagement.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;

        // Constructor
        public AccountController(
            ApplicationDbContext context,
            IPasswordHasher<User> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        // Display Login page
        [HttpGet]
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }

        // Functional Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("LoginPolicy")]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Find the user by email
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.Email == model.Email);

            if (user == null)
            {
                ModelState.AddModelError("",
                    "Invalid email or password.");

                return View(model);
            }

            // Verify the password
            var result = _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                model.Password);

            if (result == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError("",
                    "Invalid email or password.");

                return View(model);
            }

            // Retrieve assigned roles
            var roles = await _context.UserRoles
                .Where(ur => ur.UserID == user.UserID)
                .Select(ur => ur.Role.RoleName)
                .ToListAsync();

            // Check if the user has an assigned role
            if (roles.Count == 0)
            {
                ModelState.AddModelError("",
                    "Your account has no assigned role.");

                return View(model);
            }

            // Create user claims
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier,
                    user.UserID.ToString()),

                new Claim(ClaimTypes.Name,
                    user.UserName),

                new Claim(ClaimTypes.Email,
                    user.Email)
            };

            // Add assigned roles
            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            // Create authentication identity
            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            // Remember Me functionality
            var properties = new AuthenticationProperties
            {
                IsPersistent = model.RememberMe
            };

            // Sign in the user
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                properties);

            // Redirect Admin to Admin Dashboard
            if (roles.Contains("Admin"))
            {
                return RedirectToAction("Index", "Admin");
            }

            // Redirect other users to homepage
            return RedirectToAction("Index", "Home");
        }

        // Display Sign Up page
        [HttpGet]
        public IActionResult Register()
        {
            return View(new RegisterViewModel());
        }

        // Functional Registration
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Only allow Volunteer and Organization Admin
            if (model.SelectedRole != "Volunteer" &&
                model.SelectedRole != "OrganizationAdmin")
            {
                ModelState.AddModelError("SelectedRole",
                    "Invalid role selected.");

                return View(model);
            }

            // Check username and email lengths
            if (model.UserName.Length > 100 ||
                model.Email.Length > 256)
            {
                ModelState.AddModelError("",
                    "Username or email is too long.");

                return View(model);
            }

            // Check if email already exists
            bool emailExists = await _context.Users
                .AnyAsync(u => u.Email == model.Email);

            if (emailExists)
            {
                ModelState.AddModelError("Email",
                    "Email is already registered.");

                return View(model);
            }

            // Check if username already exists
            bool usernameExists = await _context.Users
                .AnyAsync(u => u.UserName == model.UserName);

            if (usernameExists)
            {
                ModelState.AddModelError("UserName",
                    "Username is already taken.");

                return View(model);
            }

            // Find the selected role
            var role = await _context.Roles
                .FirstOrDefaultAsync(
                    r => r.RoleName == model.SelectedRole);

            if (role == null)
            {
                ModelState.AddModelError("SelectedRole",
                    "Selected role was not found.");

                return View(model);
            }

            // Create a new user
            var user = new User
            {
                UserName = model.UserName,
                Email = model.Email
            };

            // Hash the password
            user.PasswordHash = _passwordHasher.HashPassword(
                user, model.Password);

            // Assign the selected role
            var userRole = new UserRole
            {
                User = user,
                RoleID = role.RoleID
            };

            // Add user and role to the database
            _context.Users.Add(user);
            _context.UserRoles.Add(userRole);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError("",
                    "Unable to register. Please try again.");

                return View(model);
            }

            // Registration successful
            TempData["SuccessMessage"] =
                "Registration successful! You may now log in.";

            return RedirectToAction("Login");
        }

        // Logout functionality
        [Microsoft.AspNetCore.Authorization.Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Index", "Home");
        }

        // Access Denied page
        [HttpGet]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = 403;
            return View();
        }
    }
}
