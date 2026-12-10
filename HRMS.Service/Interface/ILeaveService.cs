using HRMS.Service.Base;
using HRMS.Service.Models;
using System;
using System.Collections.Generic;
using System.Text;

namespace HRMS.Service.Interface
{
    public interface ILeaveService
    {
        Task<BaseResponse<bool>> CreateLeaveAsync(CreateLeave request);

        Task<int> GetLeaveBalanceAsync();

        int CalculateWorkingDays(DateOnly startDate, DateOnly endDate);

        Task<BaseResponse<List<LeaveList>>> MyLeaveListAsync(BasePaging paging);

        Task<BaseResponse<bool>> CancelLeaveAsync(int leaveRequestId);

        Task<string?> GetAttachmentFileNameAsync(int leaveId, int employeeId, bool canViewAll);

        Task<int> GetPendingApprovalCountAsync();

        Task<BaseResponse<List<LeaveList>>> PendingApprovalListAsync(BasePaging paging);

        Task<BaseResponse<bool>> ApproveLeaveAsync(int leaveRequestId, string? remarks);

        Task<BaseResponse<bool>> RejectLeaveAsync(int leaveRequestId, string? remarks);
    }
}
