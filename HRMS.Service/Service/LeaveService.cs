using HRMS.Data.Context;
using HRMS.Data.Entity;
using HRMS.LIB;
using HRMS.Service.Base;
using HRMS.Service.Interface;
using HRMS.Service.Models;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Service.Service
{
    public class LeaveService(HRMSContext context, ICurrentUserService currentUser) : ILeaveService
    {
        private readonly HRMSContext _context = context;
        private readonly ICurrentUserService _currentUser = currentUser;

        // Calculates the total working days between two dates, excluding weekends.
        public static int CalculateTotalDays(DateOnly startDate, DateOnly endDate)
        {
            int totalDays = 0;

            // Loop through each date in the given range.
            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                // Count only weekdays (Monday to Friday).
                if (date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday)
                {
                    totalDays++;
                }
            }

            return totalDays;
        }

        private async Task<bool> ValidateAnnualLeaveBalance(int employeeId, int requestedDays, bool deductsAnnualBalance)
        {
            // Skip balance validation if the leave type does not deduct annual leave.
            if (!deductsAnnualBalance)
                return true;

            var employee = await _context.MstEmployees.FirstOrDefaultAsync(x => x.Id == employeeId);

            if (employee is null)
                return false;

            var pendingDays = await _context.TrxLeaveRequests.Where(x =>
                x.EmployeeId == employeeId && x.Status == Const.STATUS_PENDING &&
                !x.IsDeleted && x.LeaveType.DeductsAnnualBalance)
                .SumAsync(x => (int?)x.TotalDays) ?? 0;

            var availableBalance = employee.AnnualLeaveBalance - pendingDays;

            return availableBalance >= requestedDays;
        }

        private async Task<bool> ValidateLeaveOverlap(int employeeId, DateOnly startDate, DateOnly endDate)
        {
            return await _context.TrxLeaveRequests.AnyAsync(x =>
                x.EmployeeId == employeeId && !x.IsDeleted && (x.Status == Const.STATUS_PENDING || x.Status == Const.STATUS_APPROVED) &&
                x.StartDate <= endDate && x.EndDate >= startDate);
        }

        public async Task<BaseResponse<bool>> CreateLeaveAsync(CreateLeave request)
        {
            var response = new BaseResponse<bool>();
            
            // Get employee id from login
            var employeeId = await _currentUser.GetEmployeeIdAsync();

            if (employeeId == null)
            {
                response.Result = false;
                response.Message = "Employee information not found.";
                return response;
            }

            // Checking for valid date
            if (request.StartDate < DateOnly.FromDateTime(DateTime.Today))
            {
                response.Result = false;
                response.Message = "Start date cannot be in the past.";
                return response;
            }

            if (request.StartDate == default || request.EndDate == default)
            {
                response.Result = false;
                response.Message = "Start date and end date are required.";
                return response;
            }

            if (request.EndDate < request.StartDate)
            {
                response.Result = false;
                response.Message = "End date cannot be earlier than start date.";
                return response;
            }

            // Checking valid date 365 days
            if (request.EndDate.DayNumber - request.StartDate.DayNumber > 364)
            {
                response.Result = false;
                response.Message = "Leave request cannot exceed 365 calendar days.";
                return response;
            }

            // Validate reason 
            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                response.Result = false;
                response.Message = "Leave reason is required.";
                return response;
            }

            if (request.Reason.Trim().Length > 500)
            {
                response.Result = false;
                response.Message = "Leave reason cannot exceed 500 characters.";
                return response;
            }

            // validate leave type
            var leaveType = await _context.MstLeaveTypes.FirstOrDefaultAsync(
                x => x.Id == request.LeaveTypeId && !x.IsDeleted);

            if (leaveType is null)
            {
                response.Result = false;
                response.Message = "Invalid leave type.";
                return response;
            }

            // Validate attachment 
            if (leaveType.RequiresAttachment && string.IsNullOrWhiteSpace(request.AttachmentPath))
            {
                response.Result = false;
                response.Message = "Attachment is required for this leave type.";
                return response;
            }

            if (!string.IsNullOrWhiteSpace(request.AttachmentPath) && request.AttachmentPath.Length > 255)
            {
                response.Result = false;
                response.Message = "Attachment path cannot exceed 255 characters.";
                return response;
            }

            // Calculate total days
            int totalDays = CalculateTotalDays(request.StartDate, request.EndDate);

            if (totalDays <= 0)
            {
                response.Result = false;
                response.Message = "The selected date range contains no working days.";
                return response;
            }

            // Validate annual leave balance
            var isBalanceValid = await ValidateAnnualLeaveBalance(employeeId.Value, totalDays, leaveType.DeductsAnnualBalance);

            if (!isBalanceValid)
            {
                response.Result = false;
                response.Message = "Insufficient annual leave balance.";
                return response;
            }

            // Validate leave overlap
            var hasOverlap = await ValidateLeaveOverlap(employeeId.Value, request.StartDate, request.EndDate);

            if (hasOverlap)
            {
                response.Result = false;
                response.Message = "You already have a leave request for this period.";
                return response;
            }

            // Create leave request
            var leaveRequest = new TrxLeaveRequest
            {
                EmployeeId = employeeId.Value,
                LeaveTypeId = request.LeaveTypeId,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                TotalDays = totalDays,
                Reason = request.Reason.Trim(),
                AttachmentPath = request.AttachmentPath,
                Status = Const.STATUS_PENDING,
                RequestDate = DateTime.UtcNow,
                Created = DateTime.Now,
                CreatedBy = await _currentUser.GetUsernameAsync()
            };

            _context.TrxLeaveRequests.Add(leaveRequest);
            await _context.SaveChangesAsync();

            response.Result = true;
            response.Message = "Leave request submitted successfully.";
            return response;
        }
    }
}
