
using HRMS.Service.Interface;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace HRMS.Security
{
    public class CurrentUserService : ICurrentUserService, IDisposable
    {
        private readonly AuthenticationStateProvider _authenticationStateProvider;

        private Task<AuthenticationState>? _authenticationStateTask;

        public CurrentUserService(AuthenticationStateProvider authenticationStateProvider)
        {
            _authenticationStateProvider = authenticationStateProvider;

            _authenticationStateProvider.AuthenticationStateChanged += OnAuthenticationStateChanged;
        }

        // Gets the latest authentication state.
        private Task<AuthenticationState> GetAuthenticationStateAsync()
        {
            return _authenticationStateTask ??= _authenticationStateProvider.GetAuthenticationStateAsync();
        }

        // Updates the cached authentication state when authentication changes.
        private void OnAuthenticationStateChanged(Task<AuthenticationState> authenticationStateTask)
        {
            _authenticationStateTask = authenticationStateTask;
        }

        // Gets the current authenticated user's username.
        public async Task<string?> GetUsernameAsync()
        {
            var state = await GetAuthenticationStateAsync();
            var name = state.User.Identity?.Name;

            // Return "System" if the username is empty or unavailable.
            return string.IsNullOrWhiteSpace(name) ? "System" : name;
        }

        // Gets the current authenticated user's ID.
        public async Task<int?> GetUserIdAsync()
        {
            var state = await GetAuthenticationStateAsync();

            var userId = state.User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Return null if the user ID is invalid or unavailable.
            return int.TryParse(userId, out var id) ? id : null;
        }

        // Gets the employee ID associated with the current user.
        public async Task<int?> GetEmployeeIdAsync()
        {
            var state = await GetAuthenticationStateAsync();

            var employeeId = state.User.FindFirstValue("EmployeeId");

            // Return null if the employee ID is invalid or unavailable.
            return int.TryParse(employeeId, out var id) ? id : null;
        }

        // Checks if the current user is in a specific role.
        public async Task<bool> IsInRoleAsync(string role)
        {
            var state = await GetAuthenticationStateAsync();

            // Return false if the role is null or empty.
            return state.User.IsInRole(role);
        }

        // Unsubscribes from authentication changes when the service is disposed.
        public void Dispose()
        {
            _authenticationStateProvider.AuthenticationStateChanged -= OnAuthenticationStateChanged;
        }
    }
}
