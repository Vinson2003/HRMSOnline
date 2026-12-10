using HRMS.Data.Context;
using HRMS.LIB;
using HRMS.Service.Base;
using HRMS.Service.Interface;
using HRMS.Service.Models;
using Microsoft.EntityFrameworkCore;

namespace HRMS.Service.Service
{
    public class DashboardService(HRMSContext context, ICurrentUserService currentUser, ILeaveService leaveService) : IDashboardService
    {
        private readonly HRMSContext _context = context;
        private readonly ICurrentUserService _currentUser = currentUser;
        private readonly ILeaveService _leaveService = leaveService;

        public async Task<BaseResponse<EmployeeDashboard>> GetEmployeeDashboardAsync()
        {
            var response = new BaseResponse<EmployeeDashboard>();

            var employeeId = await _currentUser.GetEmployeeIdAsync();

            if (employeeId == null)
            {
                response.Message = "Employee information not found.";
                return response;
            }

            // Retrieve the employee's full name from the database
            var employeeName = await _context.MstEmployees.Where(x => x.Id == employeeId.Value)
                .Select(x => x.FullName).FirstOrDefaultAsync();

            if (employeeName is null)
            {
                response.Message = "Employee information not found.";
                return response;
            }

            // Get today's date for comparison
            var today = DateOnly.FromDateTime(DateTime.Today);

            // The employee's own requests that are not deleted
            var myRequests = _context.TrxLeaveRequests.Where(x => x.EmployeeId == employeeId.Value && !x.IsDeleted);

            // Count of pending requests
            var pendingCount = await myRequests.CountAsync(x => x.Status == Const.STATUS_PENDING);

            // Sum of approved days for the current year
            var approvedDaysThisYear = await myRequests
                .Where(x => x.Status == Const.STATUS_APPROVED && x.StartDate.Year == today.Year)
                .SumAsync(x => (int?)x.TotalDays) ?? 0;

            // Get the next approved leave that is not yet ended
            var nextLeave = await myRequests
                .Where(x => x.Status == Const.STATUS_APPROVED && x.EndDate >= today)
                .OrderBy(x => x.StartDate)
                .Select(x => new NextLeave
                {
                    LeaveTypeName = x.LeaveType.TypeName,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate
                })
                .FirstOrDefaultAsync();

            // Check whether the current user can access approval statistics.
            var canViewApprovalCount =
                await _currentUser.IsInRoleAsync(Const.MANAGER_ROLE) ||
                await _currentUser.IsInRoleAsync(Const.HR_ROLE) ||
                await _currentUser.IsInRoleAsync(Const.ADMIN_ROLE);

            var pendingApprovalCount = canViewApprovalCount ? await _leaveService.GetPendingApprovalCountAsync() : (int?)null;

            // Populate the response with the dashboard data
            response.Result = new EmployeeDashboard
            {
                EmployeeName = employeeName,
                Balance = await _leaveService.GetLeaveBalanceAsync(),
                PendingCount = pendingCount,
                ApprovedDaysThisYear = approvedDaysThisYear,
                NextLeave = nextLeave,
                // Show approval count only to authorized roles.
                PendingApprovalCount = pendingApprovalCount
            };

            return response;
        }
    }
}