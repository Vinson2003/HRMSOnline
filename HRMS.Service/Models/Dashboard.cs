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

        // Null for users who cannot access company statistics.
        public CompanyDashboard? Company { get; set; }
    }

    public class NextLeave
    {
        public string LeaveTypeName { get; set; } = string.Empty;

        public DateOnly StartDate { get; set; }

        public DateOnly EndDate { get; set; }
    }

    public class CompanyDashboard
    {
        public int TotalEmployees { get; set; }

        public int OnLeaveToday { get; set; }

        public List<DepartmentCount> EmployeesPerDepartment { get; set; } = new();
    }

    public class DepartmentCount
    {
        public string DepartmentName { get; set; } = string.Empty;

        public int EmployeeCount { get; set; }
    }
}
