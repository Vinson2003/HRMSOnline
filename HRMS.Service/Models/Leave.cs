using System;
using System.Collections.Generic;
using System.Text;

namespace HRMS.Service.Models
{
    public class LeaveList
    {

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
