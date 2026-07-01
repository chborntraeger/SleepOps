using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Models;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class EditRequestModel : PageModel
{
    private readonly BookingRepository _repository;
    private readonly UserRepository _users;
    private readonly UserMailer _mailer;

    public EditRequestModel(BookingRepository repository, UserRepository users, UserMailer mailer)
    {
        _repository = repository;
        _users = users;
        _mailer = mailer;
    }

    [BindProperty]
    public RequestInput Input { get; set; } = new();

    public BookingRequest? ExistingRequest { get; private set; }
    public IReadOnlyList<BookingRequest> Conflicts { get; private set; } = [];
    public string MinArrivalIso { get; private set; } = DateOnly.FromDateTime(DateTime.Today).ToString("O");
    public string MinDepartureIso { get; private set; } = DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToString("O");

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!EnsureAuthenticated())
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        ExistingRequest = await _repository.GetByIdAsync(id);
        if (!CanEdit(ExistingRequest))
        {
            return RedirectToPage("/MyRequests");
        }

        PopulateInput(ExistingRequest!);
        SetDateMinimums(ExistingRequest!);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!EnsureAuthenticated())
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        ExistingRequest = await _repository.GetByIdAsync(id);
        if (!CanEdit(ExistingRequest))
        {
            return RedirectToPage("/MyRequests");
        }

        SetDateMinimums(ExistingRequest!);
        var dateChanged = Input.ArrivalDate != ExistingRequest!.ArrivalDate ||
            Input.DepartureDate != ExistingRequest.DepartureDate;

        ValidateRequest(dateChanged);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        Conflicts = dateChanged
            ? await _repository.FindOverlappingAsync(Input.ArrivalDate, Input.DepartureDate, ExistingRequest.Id)
            : await _repository.FindOverlappingAsync(ExistingRequest.ArrivalDate, ExistingRequest.DepartureDate, ExistingRequest.Id);

        var updatedRequest = new BookingRequest
        {
            Id = ExistingRequest.Id,
            UserId = ExistingRequest.UserId,
            ArrivalDate = Input.ArrivalDate,
            DepartureDate = Input.DepartureDate,
            GuestCount = Input.GuestCount,
            BreakfastIncluded = Input.BreakfastIncluded,
            Comment = Input.Comment,
            Status = dateChanged ? BookingStatus.Pending : ExistingRequest.Status,
            HasConflict = Conflicts.Count > 0,
            CreatedAt = ExistingRequest.CreatedAt
        };

        await _repository.UpdateAsync(updatedRequest);

        if (dateChanged)
        {
            await NotifyAdminsAsync(updatedRequest, Conflicts);
        }

        return RedirectToPage("/MyRequests");
    }

    private bool EnsureAuthenticated()
    {
        return AuthSession.IsAuthenticated(HttpContext);
    }

    private bool CanEdit(BookingRequest? request)
    {
        var userId = AuthSession.GetUserId(HttpContext);
        return request is not null && userId.HasValue && request.UserId == userId.Value;
    }

    private void PopulateInput(BookingRequest request)
    {
        Input = new RequestInput
        {
            ArrivalDate = request.ArrivalDate,
            DepartureDate = request.DepartureDate,
            GuestCount = request.GuestCount,
            BreakfastIncluded = request.BreakfastIncluded,
            Comment = request.Comment
        };
    }

    private void SetDateMinimums(BookingRequest request)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var tomorrow = today.AddDays(1);
        MinArrivalIso = (request.ArrivalDate < today ? request.ArrivalDate : today).ToString("O");
        MinDepartureIso = (request.DepartureDate < tomorrow ? request.DepartureDate : tomorrow).ToString("O");
    }

    private async Task NotifyAdminsAsync(BookingRequest request, IReadOnlyList<BookingRequest> conflicts)
    {
        var admins = await _users.GetAdminsAsync();
        var requesterEmail = AuthSession.GetEmail(HttpContext);

        foreach (var admin in admins)
        {
            await _mailer.SendBookingRequestUpdatedNotificationAsync(admin, request, requesterEmail, conflicts);
        }
    }

    private void ValidateRequest(bool dateChanged)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (dateChanged && Input.ArrivalDate < today)
        {
            ModelState.AddModelError("Input.ArrivalDate", "Arrival Date cannot be moved into the past.");
        }

        if (Input.DepartureDate <= Input.ArrivalDate)
        {
            ModelState.AddModelError("Input.DepartureDate", "Departure Date must be after Arrival Date.");
        }
    }

    public sealed class RequestInput
    {
        [Required]
        public DateOnly ArrivalDate { get; set; }

        [Required]
        public DateOnly DepartureDate { get; set; }

        [Range(1, 5, ErrorMessage = "Guest Count must be between 1 and 5.")]
        public int GuestCount { get; set; } = 1;

        public bool BreakfastIncluded { get; set; }

        [StringLength(800, ErrorMessage = "Operational Notes must stay below 800 characters.")]
        public string? Comment { get; set; }
    }
}
