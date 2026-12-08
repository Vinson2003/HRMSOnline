using System;
using System.Collections.Generic;
using System.Text;

namespace HRMS.Service.Models
{
    public class LeaveList
    {
        public int Id { get; set; }

        public int EmployeeId { get; set; }

        public string? EmployeeName { get; set; }

        public int LeaveTypeId { get; set; }

        public string LeaveTypeName { get; set; } = null!;

        public DateOnly StartDate { get; set; }

        public DateOnly EndDate { get; set; }

        public int TotalDays { get; set; }

        public string Reason { get; set; } = null!;

        public string? AttachmentPath { get; set; }

        public string Status { get; set; } = null!;

        public DateTime RequestDate { get; set; }

        public DateTime Created { get; set; }

        public string? CreatedBy { get; set; }

        public string ApproverName { get; set; } = null!;

        public string? Remarks { get; set; }
    }

    public class CreateLeave
    {
        public int LeaveTypeId { get; set; }

        public DateOnly StartDate { get; set; }

        public DateOnly EndDate { get; set; }

        public string Reason { get; set; } = null!;

        public string? AttachmentPath { get; set; }
    }
}
