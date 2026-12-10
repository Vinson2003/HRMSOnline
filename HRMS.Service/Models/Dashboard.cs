using System;
using System.Collections.Generic;
using System.Text;

namespace HRMS.Service.Models
{
    public class EmployeeDashboard
    {
        public string EmployeeName { get; set; } = string.Empty;

        public int Balance { get; set; }

        public int PendingCount { get; set; }

        public int ApprovedDaysThisYear { get; set; }

        public NextLeave? NextLeave { get; set; }

        // Null when the current user cannot access approval statistics.
        public int? PendingApprovalCount { get; set; }
    }

    public class NextLeave
    {
        public string LeaveTypeName { get; set; } = string.Empty;

        public DateOnly StartDate { get; set; }

        public DateOnly EndDate { get; set; }
    }
}
