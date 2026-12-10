using HRMS.Data.Context;
using HRMS.Data.Entity;
using HRMS.LIB;
using HRMS.Service.Base;
using HRMS.Service.Interface;
using HRMS.Service.Models;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HRMS.Service.Service
{
    public class LeaveService(HRMSContext context, ICurrentUserService currentUser) : ILeaveService
    {
        private readonly HRMSContext _context = context;
        private readonly ICurrentUserService _currentUser = currentUser;

        // Days of the employee's pending requests whose leave type deducts the annual balance
        private async Task<int> GetPendingDeductingDaysAsync(int employeeId)
        {
            return await _context.TrxLeaveRequests
                .Where(x => x.EmployeeId == employeeId && x.Status == Const.STATUS_PENDING &&
                            !x.IsDeleted && x.LeaveType.DeductsAnnualBalance)
                .SumAsync(x => (int?)x.TotalDays) ?? 0;
        }

        // Gets the current employee's available annual leave balance.
        public async Task<int> GetLeaveBalanceAsync()
        {
            var employeeId = await _currentUser.GetEmployeeIdAsync();

            if (employeeId == null)
                return 0;

            var employee = await _context.MstEmployees.FirstOrDefaultAsync(x => x.Id == employeeId.Value);

            if (employee is null)
                return 0;

            // Subtract pending leave days from the annual leave balance.
            return employee.AnnualLeaveBalance - await GetPendingDeductingDaysAsync(employeeId.Value);
        }

        // Calculates the total working days within the given date range.
        public int CalculateWorkingDays(DateOnly startDate, DateOnly endDate)
        {
            // Return 0 if the date range is invalid or exceeds 365 days.
            if (endDate < startDate || endDate.DayNumber - startDate.DayNumber > 364)
                return 0;

            return CalculateTotalDays(startDate, endDate);
        }

        // Counts weekdays, excluding Saturdays and Sundays.
        public static int CalculateTotalDays(DateOnly startDate, DateOnly endDate)
        {
            int totalDays = 0;

            for (var date = startDate; date <= endDate; date = date.AddDays(1))
            {
                if (date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday)
                {
                    totalDays++;
                }
            }

            return totalDays;
        }

        // Checks whether the employee has enough annual leave balance.
        private async Task<bool> ValidateAnnualLeaveBalance(int employeeId, int requestedDays, bool deductsAnnualBalance)
        {
            // Skip validation if the leave type does not deduct annual leave.
            if (!deductsAnnualBalance)
                return true;

            // Get the employee's information.
            var employee = await _context.MstEmployees.FirstOrDefaultAsync(x => x.Id == employeeId);

            if (employee is null)
                return false;

            // Calculate the available annual leave balance.
            var availableBalance = employee.AnnualLeaveBalance - await GetPendingDeductingDaysAsync(employeeId);

            // Check whether the balance is enough for the requested days.
            return availableBalance >= requestedDays;
        }

        // Checks whether the requested dates overlap with existing leave requests.
        private async Task<bool> ValidateLeaveOverlap(int employeeId, DateOnly startDate, DateOnly endDate)
        {
            return await _context.TrxLeaveRequests.AnyAsync(x =>
                x.EmployeeId == employeeId && !x.IsDeleted && 
                (x.Status == Const.STATUS_PENDING || x.Status == Const.STATUS_APPROVED) &&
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

            if (request.StartDate == default || request.EndDate == default)
            {
                response.Result = false;
                response.Message = "Start date and end date are required.";
                return response;
            }

            // Checking for valid date
            if (request.StartDate < DateOnly.FromDateTime(DateTime.Today))
            {
                response.Result = false;
                response.Message = "Start date cannot be in the past.";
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

            // Validate leave type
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
                Created = DateTime.UtcNow,
                CreatedBy = await _currentUser.GetUsernameAsync()
            };

            _context.TrxLeaveRequests.Add(leaveRequest);
            await _context.SaveChangesAsync();

            response.Result = true;
            response.Message = "Leave request submitted successfully.";
            return response;
        }

        // Retrieves the list of leave requests for the currently logged-in employee.
        public async Task<BaseResponse<List<LeaveList>>> MyLeaveListAsync(BasePaging paging)
        {
            var response = new BaseResponse<List<LeaveList>>();

            var employeeId = await _currentUser.GetEmployeeIdAsync();

            if (employeeId == null)
            {
                response.Message = "Employee information not found.";
                return response;
            }

            // Only the requests of the signed-in employee
            var leaves = _context.TrxLeaveRequests
            .Where(x => x.EmployeeId == employeeId.Value && !x.IsDeleted)
            .Select(x => new LeaveList
            {
                Id = x.Id,
                EmployeeId = x.EmployeeId,
                LeaveTypeId = x.LeaveTypeId,
                LeaveTypeName = x.LeaveType.TypeName,
                StartDate = x.StartDate,
                EndDate = x.EndDate,
                TotalDays = x.TotalDays,
                Reason = x.Reason,
                AttachmentPath = x.AttachmentPath,
                Status = x.Status,
                RequestDate = x.RequestDate,

                Remarks = x.TrxLeaveApprovals
                    .OrderByDescending(a => a.ActionDate)
                    .ThenByDescending(a => a.Id).Select(a => a.Remarks).FirstOrDefault(),

                ApproverName = x.TrxLeaveApprovals
                    .OrderByDescending(a => a.ActionDate)
                    .ThenByDescending(a => a.Id).Select(a => a.Approver.FullName).FirstOrDefault() ?? string.Empty
            });

            var columnMappings = new Dictionary<string, Expression<Func<LeaveList, object?>>>
            {
                ["Id"] = leave => leave.Id,
                ["LeaveTypeName"] = leave => leave.LeaveTypeName,
                ["StartDate"] = leave => leave.StartDate,
                ["TotalDays"] = leave => leave.TotalDays,
                ["Status"] = leave => leave.Status,
                ["RequestDate"] = leave => leave.RequestDate
            };

            if (paging.Column is not null && columnMappings.TryGetValue(paging.Column, out var keySelector))
            {
                leaves = paging.SortBy == Const.PAGING_SORT_ASC ? leaves.OrderBy(keySelector) : leaves.OrderByDescending(keySelector);
            }
            else
            {
                // Default order: newest request first
                leaves = leaves.OrderByDescending(x => x.RequestDate).ThenByDescending(x => x.Id);
            }

            var total = await leaves.CountAsync();
            var result = await leaves.Skip(paging.Start).Take(paging.Length).ToListAsync();

            response.Total = total;
            response.Result = result;
            return response;
        }

        // Deletes a leave request for the currently logged-in employee.
        public async Task<BaseResponse<bool>> CancelLeaveAsync(int leaveRequestId)
        {
            var response = new BaseResponse<bool>();

            var employeeId = await _currentUser.GetEmployeeIdAsync();

            if (employeeId == null)
            {
                response.Result = false;
                response.Message = "Employee information not found.";
                return response;
            }

            var leaveRequest = await _context.TrxLeaveRequests.FirstOrDefaultAsync(
                x => x.Id == leaveRequestId && x.EmployeeId == employeeId.Value && !x.IsDeleted);

            if (leaveRequest is null)
            {
                response.Result = false;
                response.Message = "Leave request not found.";
                return response;
            }

            // Only pending requests can be cancelled
            if (leaveRequest.Status != Const.STATUS_PENDING)
            {
                response.Result = false;
                response.Message = "Only pending leave requests can be cancelled.";
                return response;
            }

            leaveRequest.Status = Const.STATUS_CANCELLED;
            leaveRequest.Updated = DateTime.UtcNow;
            leaveRequest.UpdatedBy = await _currentUser.GetUsernameAsync();

            await _context.SaveChangesAsync();

            response.Result = true;
            response.Message = "Leave request cancelled successfully.";
            return response;
        }

        // Returns the stored file name only when the caller may see this attachment, otherwise null
        public async Task<string?> GetAttachmentFileNameAsync(int leaveId, int employeeId, bool canViewAll)
        {
            return await _context.TrxLeaveRequests
                .Where(x => x.Id == leaveId && !x.IsDeleted && x.AttachmentPath != null
                            && (canViewAll || x.EmployeeId == employeeId || x.Employee.ManagerId == employeeId))
                .Select(x => x.AttachmentPath)
                .FirstOrDefaultAsync();
        }


        // Admin and HR can decide on every request; a Manager only on direct reports
        private async Task<bool> CanDecideAllAsync()
        {
            return await _currentUser.IsInRoleAsync(Const.ADMIN_ROLE) || await _currentUser.IsInRoleAsync(Const.HR_ROLE);
        }

        // Builds the pending approval query for the current user.
        private async Task<IQueryable<TrxLeaveRequest>> GetPendingApprovalQueryAsync()
        {
            var approverId = await _currentUser.GetEmployeeIdAsync();

            if (approverId == null)
                return _context.TrxLeaveRequests.Where(x => false);

            var canDecideAll = await CanDecideAllAsync();
            var isManager = await _currentUser.IsInRoleAsync(Const.MANAGER_ROLE);

            // Only Manager, HR, and Admin can access pending approvals.
            if (!canDecideAll && !isManager)
                return _context.TrxLeaveRequests.Where(x => false);

            return _context.TrxLeaveRequests.Where(x => !x.IsDeleted && x.Status == Const.STATUS_PENDING
                    && x.EmployeeId != approverId.Value
                    && (canDecideAll || x.Employee.ManagerId == approverId.Value));
        }

        // Counts pending requests the current user can decide.
        public async Task<int> GetPendingApprovalCountAsync()
        {
            var query = await GetPendingApprovalQueryAsync();

            return await query.CountAsync();
        }

        public async Task<BaseResponse<List<LeaveList>>> PendingApprovalListAsync(BasePaging paging)
        {
            var response = new BaseResponse<List<LeaveList>>();

            // Reuse the same query as the dashboard count.
            var leaves = (await GetPendingApprovalQueryAsync())
                .Select(x => new LeaveList
                {
                    Id = x.Id,
                    EmployeeId = x.EmployeeId,
                    EmployeeName = x.Employee.FullName,
                    LeaveTypeId = x.LeaveTypeId,
                    LeaveTypeName = x.LeaveType.TypeName,
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    TotalDays = x.TotalDays,
                    Reason = x.Reason,
                    AttachmentPath = x.AttachmentPath,
                    Status = x.Status,
                    RequestDate = x.RequestDate
                });

            var columnMappings = new Dictionary<string, Expression<Func<LeaveList, object?>>>
            {
                ["Id"] = leave => leave.Id,
                ["EmployeeName"] = leave => leave.EmployeeName,
                ["LeaveTypeName"] = leave => leave.LeaveTypeName,
                ["StartDate"] = leave => leave.StartDate,
                ["TotalDays"] = leave => leave.TotalDays,
                ["RequestDate"] = leave => leave.RequestDate
            };

            if (paging.Column is not null && columnMappings.TryGetValue(paging.Column, out var keySelector))
            {
                leaves = paging.SortBy == Const.PAGING_SORT_ASC ? leaves.OrderBy(keySelector) : leaves.OrderByDescending(keySelector);
            }
            else
            {
                // Oldest request first.
                leaves = leaves.OrderBy(x => x.RequestDate).ThenBy(x => x.Id);
            }

            response.Total = await leaves.CountAsync();
            response.Result = await leaves.Skip(paging.Start).Take(paging.Length).ToListAsync();

            return response;
        }

        // Approves or rejects a leave request based on the provided parameters.
        public Task<BaseResponse<bool>> ApproveLeaveAsync(int leaveRequestId, string? remarks)
            => DecideLeaveAsync(leaveRequestId, remarks, approve: true);

        // Rejects a leave request based on the provided parameters.
        public Task<BaseResponse<bool>> RejectLeaveAsync(int leaveRequestId, string? remarks)
            => DecideLeaveAsync(leaveRequestId, remarks, approve: false);

        private async Task<BaseResponse<bool>> DecideLeaveAsync(int leaveRequestId, string? remarks, bool approve)
        {
            var response = new BaseResponse<bool>();

            var approverId = await _currentUser.GetEmployeeIdAsync();

            if (approverId == null)
            {
                response.Message = "Employee information not found.";
                return response;
            }

            remarks = remarks?.Trim();

            if (!approve && string.IsNullOrWhiteSpace(remarks))
            {
                response.Message = "Remarks are required when rejecting a leave request.";
                return response;
            }

            if (remarks is { Length: > 255 })
            {
                response.Message = "Remarks cannot exceed 255 characters.";
                return response;
            }

            // Retrieve the leave request and check if the current user can decide on it.
            var request = await _context.TrxLeaveRequests
                .Include(x => x.Employee)
                .Include(x => x.LeaveType)
                .FirstOrDefaultAsync(x => x.Id == leaveRequestId && !x.IsDeleted);

            // A request the user may not decide on is reported as "not found" so its existence is not revealed
            var canDecide = request is not null
                            && request.EmployeeId != approverId.Value
                            && (await CanDecideAllAsync() || request.Employee.ManagerId == approverId.Value);

            if (request is null || !canDecide)
            {
                response.Message = "Leave request not found.";
                return response;
            }

            if (request.Status != Const.STATUS_PENDING)
            {
                response.Message = "This leave request has already been processed.";
                return response;
            }

            var days = request.TotalDays;
            var deductsBalance = approve && request.LeaveType.DeductsAnnualBalance;
            var newStatus = approve ? Const.STATUS_APPROVED : Const.STATUS_REJECTED;
            var username = await _currentUser.GetUsernameAsync();

            // Everything below succeeds together or not at all (leaving the block without Commit rolls back)
            await using var transaction = await _context.Database.BeginTransactionAsync();

            // Only a request that is still Pending changes; exactly one row must be affected
            var changed = await _context.TrxLeaveRequests
                .Where(x => x.Id == leaveRequestId && x.Status == Const.STATUS_PENDING)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Status, newStatus)
                    .SetProperty(x => x.Updated, DateTime.UtcNow)
                    .SetProperty(x => x.UpdatedBy, username));

            if (changed != 1)
            {
                response.Message = "This leave request has already been processed.";
                return response;
            }

            if (deductsBalance)
            {
                // Guarded update: the balance is only reduced when it still covers the days
                var deducted = await _context.MstEmployees
                    .Where(e => e.Id == request.EmployeeId && e.AnnualLeaveBalance >= days)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(e => e.AnnualLeaveBalance, e => e.AnnualLeaveBalance - days)
                        .SetProperty(e => e.Updated, DateTime.UtcNow)
                        .SetProperty(e => e.UpdatedBy, username));

                if (deducted != 1)
                {
                    response.Message = "Insufficient annual leave balance.";
                    return response;
                }
            }

            _context.TrxLeaveApprovals.Add(new TrxLeaveApproval
            {
                LeaveRequestId = leaveRequestId,
                ApproverId = approverId.Value,
                ActionStatus = newStatus,
                ActionDate = DateTime.UtcNow,
                Remarks = remarks,
                Created = DateTime.UtcNow,
                CreatedBy = username
            });

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            response.Result = true;
            response.Message = approve ? "Leave request approved." : "Leave request rejected.";
            return response;
        }
    }
}
