using System.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;
using BCrypt.Net; // Add this using statement

[Route("api/[controller]")]
[ApiController]
public class AuthController : ControllerBase
{
    private readonly string _connectionString;

    public AuthController(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("DefaultConnection");
    }

    [HttpPost("register")]
    public IActionResult Register([FromBody] UserRegistrationRequest request)
    {
        using (SqlConnection connection = new SqlConnection(_connectionString))
        {
            string query = "INSERT INTO Users (FullName, EmployeeId, Email, Password, Department, Role) VALUES (@FullName, @EmployeeId, @Email, @Password, @Department, 'employee')";
            SqlCommand command = new SqlCommand(query, connection);

            // Hash the password before saving
            string hashedPassword = BCrypt.Net.BCrypt.HashPassword(request.password);

            command.Parameters.AddWithValue("@FullName", request.full_name);
            command.Parameters.AddWithValue("@EmployeeId", request.employee_id);
            command.Parameters.AddWithValue("@Email", request.email);
            command.Parameters.AddWithValue("@Password", hashedPassword);
            command.Parameters.AddWithValue("@Department", request.department);

            try
            {
                connection.Open();
                command.ExecuteNonQuery();
                return Ok(new { success = true, message = "Registration successful" });
            }
            catch (SqlException ex)
            {
                // Handle duplicate employee ID/email or other errors
                return BadRequest(new { success = false, message = "Registration failed." });
            }
        }
    }

    [HttpPost("login")]
    public IActionResult Login([FromBody] UserLoginRequest request)
    {
        using (SqlConnection connection = new SqlConnection(_connectionString))
        {
            string query = "SELECT FullName, EmployeeId, Password, Role FROM Users WHERE (Email = @EmailOrId OR EmployeeId = @EmailOrId)";
            SqlCommand command = new SqlCommand(query, connection);
            command.Parameters.AddWithValue("@EmailOrId", request.email_id);

            connection.Open();
            SqlDataReader reader = command.ExecuteReader();

            if (reader.Read())
            {
                string storedHashedPassword = reader["Password"].ToString();
                string userRole = reader["Role"].ToString();

                if (BCrypt.Net.BCrypt.Verify(request.password, storedHashedPassword) && userRole.ToLower() == request.role_select.ToLower())
                {
                    var user = new
                    {
                        fullName = reader["FullName"].ToString(),
                        employeeId = reader["EmployeeId"].ToString(),
                        role = userRole
                    };
                    return Ok(new { success = true, user = user });
                }
            }
            return Unauthorized(new { success = false, message = "Invalid credentials." });
        }
    }
}