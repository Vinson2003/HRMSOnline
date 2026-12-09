using HRMS.Service.Base;
using HRMS.Service.Models;

namespace HRMS.Service.Interface
{
    public interface IDashboardService
    {
        Task<BaseResponse<EmployeeDashboard>> GetEmployeeDashboardAsync();
    }
}
