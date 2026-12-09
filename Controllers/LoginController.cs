using System;
using System.Data.Entity;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Mvc;

namespace HelpDeskSoporteTecnico.Controllers
{
    public class LoginController : Controller
    {
        private HelpDeskDBEntities db = new HelpDeskDBEntities();

        // GET: /Login
        public ActionResult Index()
        {
            if (Session["UsuarioId"] != null)
            {
                return RedirectToAction("Index", "Home");
            }
            return View();
        }

        // POST: /Login
        [HttpPost]
        public ActionResult Index(string nombre, string contrasena)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(contrasena))
                {
                    ViewBag.Error = "Ingresa tu nombre de usuario y contraseña.";
                    return View();
                }

                string nombreBuscado = nombre.Trim().ToLower();

                var usuario = db.Usuarios
                    .Include(u => u.Role)
                    .FirstOrDefault(u => u.NombreCompleto.Trim().ToLower() == nombreBuscado);

                if (usuario == null)
                {
                    ViewBag.Error = "No se encontró ningún usuario con el nombre: " + nombre;
                    return View();
                }

                if (!usuario.Activo)
                {
                    ViewBag.Error = "El usuario existe pero está inactivo (Activo = false).";
                    return View();
                }

                string hashIngresado = CalcularSha256(contrasena);
                bool claveCorrecta =
                    string.Equals(usuario.ContrasenaHash, hashIngresado, StringComparison.OrdinalIgnoreCase) ||
                    usuario.ContrasenaHash == contrasena;

                if (!claveCorrecta)
                {
                    ViewBag.Error = "La contraseña ingresada no coincide.";
                    return View();
                }

                string rol = usuario.Role != null ? usuario.Role.NombreRol : "Solicitante";

                Session["UsuarioId"] = usuario.UsuarioId;
                Session["NombreCompleto"] = usuario.NombreCompleto;
                Session["Correo"] = usuario.Correo;
                Session["Rol"] = rol;

                return RedirectToAction("Index", "Home");
            }
            catch (Exception ex)
            {
                ViewBag.Error = "Error al conectar o validar: " + ex.Message;
                return View();
            }
        }

        public ActionResult Logout()
        {
            Session.Clear();
            Session.Abandon();
            return RedirectToAction("Index", "Login");
        }

        public ActionResult AccesoDenegado()
        {
            return View();
        }

        // Helper para tus controladores (UsuariosController, RolesController, etc.)
        public static bool TieneRol(HttpContextBase context, params string[] rolesPermitidos)
        {
            if (context == null || context.Session == null || context.Session["Rol"] == null)
                return false;

            string rolActual = context.Session["Rol"].ToString();
            return rolesPermitidos.Any(r => string.Equals(r, rolActual, StringComparison.OrdinalIgnoreCase));
        }

        private string CalcularSha256(string texto)
        {
            using (SHA256 sha256 = SHA256.Create())
            {
                byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(texto));
                var sb = new StringBuilder();
                foreach (byte b in bytes)
                {
                    sb.Append(b.ToString("x2"));
                }
                return sb.ToString();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) db.Dispose();
            base.Dispose(disposing);
        }
    }
}