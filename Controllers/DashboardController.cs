using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Mvc;

namespace HelpDeskSoporteTecnico.Controllers
{
    public class DashboardController : Controller
    {
        // Conexión a la base de datos
        private HelpDeskDBEntities db = new HelpDeskDBEntities();

        protected override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            if (Session["UsuarioId"] == null)
            {
                filterContext.Result = RedirectToAction("Index", "Login");
                return;
            }

            if (!LoginController.TieneRol(HttpContext, "Administrador", "Técnico", "Tecnico"))
            {
                filterContext.Result = RedirectToAction("AccesoDenegado", "Login");
                return;
            }

            base.OnActionExecuting(filterContext);
        }

        // GET: Dashboard
        public ActionResult Index()
        {
            var todosTickets = db.Tickets.ToList();

            // Total de tickets
            int totalTickets = todosTickets.Count;

            // Tickets por estado (insensible a mayúsculas/minúsculas y espacios)
            int abiertos = todosTickets.Count(t =>
                string.Equals((t.Estado ?? "").Trim(), "Abierto", StringComparison.OrdinalIgnoreCase));

            int enProceso = todosTickets.Count(t =>
                string.Equals((t.Estado ?? "").Trim(), "En Proceso", StringComparison.OrdinalIgnoreCase));

            int cerrados = todosTickets.Count(t =>
                string.Equals((t.Estado ?? "").Trim(), "Cerrado", StringComparison.OrdinalIgnoreCase));

            int soloResueltos = todosTickets.Count(t =>
                string.Equals((t.Estado ?? "").Trim(), "Resuelto", StringComparison.OrdinalIgnoreCase));

            // Si quieres que "Resueltos" incluya también los "Cerrados":
            int resueltos = soloResueltos + cerrados;

            // Tickets por prioridad
            int prioridadAlta = todosTickets.Count(t =>
                string.Equals((t.Prioridad ?? "").Trim(), "Alta", StringComparison.OrdinalIgnoreCase));

            int prioridadMedia = todosTickets.Count(t =>
                string.Equals((t.Prioridad ?? "").Trim(), "Media", StringComparison.OrdinalIgnoreCase));

            int prioridadBaja = todosTickets.Count(t =>
                string.Equals((t.Prioridad ?? "").Trim(), "Baja", StringComparison.OrdinalIgnoreCase));

            // Enviar indicadores a la vista
            ViewBag.TotalTickets = totalTickets;
            ViewBag.TicketsAbiertos = abiertos;
            ViewBag.TicketsEnProceso = enProceso;
            ViewBag.TicketsResueltos = resueltos;
            ViewBag.TicketsSoloResueltos = soloResueltos;
            ViewBag.TicketsCerrados = cerrados;

            // Datos para gráfico de estados
            ViewBag.EstadosLabels = new[]
            {
                "Abiertos",
                "En proceso",
                "Resueltos",
                "Cerrados"
            };

            ViewBag.EstadosValores = new[]
            {
                abiertos,
                enProceso,
                soloResueltos,
                cerrados
            };

            // Datos para gráfico de prioridades
            ViewBag.PrioridadesLabels = new[]
            {
                "Alta",
                "Media",
                "Baja"
            };

            ViewBag.PrioridadesValores = new[]
            {
                prioridadAlta,
                prioridadMedia,
                prioridadBaja
            };

            // Últimos tickets registrados
            ViewBag.TicketsRecientes = db.Tickets
                .OrderByDescending(t => t.FechaCreacion)
                .Take(8)
                .ToList();

            return View();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                db.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}