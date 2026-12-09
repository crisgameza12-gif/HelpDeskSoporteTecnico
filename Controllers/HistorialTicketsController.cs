using System;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web.Mvc;
using HelpDeskSoporteTecnico;

namespace HelpDeskSoporteTecnico.Controllers
{
    public class HistorialTicketsController : Controller
    {
        private HelpDeskDBEntities db = new HelpDeskDBEntities();

        // ==========================================
        // CONTROL DE SESIÓN Y ROLES
        // ==========================================

        private int? ObtenerUsuarioId()
        {
            if (Session["UsuarioId"] == null)
                return null;

            int id;
            if (int.TryParse(Session["UsuarioId"].ToString(), out id))
                return id;

            return null;
        }

        private string ObtenerRol()
        {
            return Session["Rol"] == null
                ? ""
                : Session["Rol"].ToString().Trim();
        }

        private bool EsAdministrador()
        {
            return string.Equals(ObtenerRol(), "Administrador", StringComparison.OrdinalIgnoreCase);
        }

        private bool EsTecnico()
        {
            string rol = ObtenerRol();
            return string.Equals(rol, "Tecnico", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rol, "Técnico", StringComparison.OrdinalIgnoreCase);
        }

        private bool EsSolicitante()
        {
            return string.Equals(ObtenerRol(), "Solicitante", StringComparison.OrdinalIgnoreCase);
        }

        private ActionResult VerificarSesion()
        {
            if (ObtenerUsuarioId() == null)
                return RedirectToAction("Index", "Login");

            if (!EsAdministrador() && !EsTecnico() && !EsSolicitante())
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            return null;
        }

        // ==========================================
        // TICKETS PERMITIDOS SEGÚN ROL
        // ==========================================

        private IQueryable<Ticket> ObtenerTicketsPermitidos()
        {
            int? usuarioId = ObtenerUsuarioId();
            if (usuarioId == null)
                return db.Tickets.Where(t => false);

            var tickets = db.Tickets.AsQueryable();

            if (EsAdministrador())
                return tickets;

            if (EsTecnico())
                return tickets.Where(t => t.TecnicoAsignadoId == usuarioId.Value);

            if (EsSolicitante())
                return tickets.Where(t => t.SolicitanteId == usuarioId.Value);

            return db.Tickets.Where(t => false);
        }

        private bool PuedeAccederHistorial(HistorialTicket historial)
        {
            if (historial == null)
                return false;

            if (EsAdministrador())
                return true;

            int? usuarioId = ObtenerUsuarioId();
            if (usuarioId == null || historial.Ticket == null)
                return false;

            if (EsTecnico())
                return historial.Ticket.TecnicoAsignadoId == usuarioId.Value;

            if (EsSolicitante())
                return historial.Ticket.SolicitanteId == usuarioId.Value;

            return false;
        }

        private bool PuedeGestionarRegistro(HistorialTicket historial)
        {
            if (historial == null)
                return false;

            if (EsAdministrador())
                return true;

            int? usuarioId = ObtenerUsuarioId();
            if (usuarioId == null)
                return false;

            return historial.UsuarioId == usuarioId.Value && PuedeAccederHistorial(historial);
        }

        private void CargarListas(HistorialTicket historial = null)
        {
            var tickets = ObtenerTicketsPermitidos()
                .OrderByDescending(t => t.FechaCreacion)
                .ToList();

            ViewBag.TicketId = new SelectList(
                tickets,
                "TicketId",
                "Titulo",
                historial != null ? (object)historial.TicketId : null
            );

            ViewBag.UsuarioId = new SelectList(
                db.Usuarios
                    .Where(u => u.Activo)
                    .OrderBy(u => u.NombreCompleto)
                    .ToList(),
                "UsuarioId",
                "NombreCompleto",
                historial != null ? (object)historial.UsuarioId : null
            );

            ViewBag.EsAdministrador = EsAdministrador();
        }

        // ==========================================
        // INDEX - LISTAR HISTORIAL FILTRADO POR ROL
        // ==========================================

        public ActionResult Index()
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            var historial = db.HistorialTickets
                .Include(h => h.Ticket)
                .Include(h => h.Usuario)
                .Include(h => h.Usuario.Role)
                .AsQueryable();

            if (!EsAdministrador())
            {
                int usuarioId = ObtenerUsuarioId().Value;

                if (EsTecnico())
                    historial = historial.Where(h => h.Ticket.TecnicoAsignadoId == usuarioId);
                else if (EsSolicitante())
                    historial = historial.Where(h => h.Ticket.SolicitanteId == usuarioId);
            }

            ViewBag.UsuarioActualId = ObtenerUsuarioId();
            ViewBag.EsAdministrador = EsAdministrador();

            return View(
                historial
                    .OrderByDescending(h => h.FechaRegistro)
                    .ToList()
            );
        }

        // ==========================================
        // DETAILS
        // ==========================================

        public ActionResult Details(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            var historial = db.HistorialTickets
                .Include(h => h.Ticket)
                .Include(h => h.Usuario)
                .Include(h => h.Usuario.Role)
                .FirstOrDefault(h => h.HistorialId == id);

            if (historial == null)
                return HttpNotFound();

            if (!PuedeAccederHistorial(historial))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            ViewBag.PuedeGestionar = PuedeGestionarRegistro(historial);

            return View(historial);
        }

        // ==========================================
        // CREATE
        // ==========================================

        public ActionResult Create()
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            CargarListas();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create([Bind(Include = "HistorialId,TicketId,Accion,Detalle")] HistorialTicket historialTicket)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            int usuarioId = ObtenerUsuarioId().Value;

            bool ticketPermitido = ObtenerTicketsPermitidos()
                .Any(t => t.TicketId == historialTicket.TicketId);

            if (!ticketPermitido)
                ModelState.AddModelError("TicketId", "No tiene permiso para registrar actividad en este ticket.");

            historialTicket.UsuarioId = usuarioId;
            historialTicket.FechaRegistro = DateTime.Now;

            ModelState.Remove("UsuarioId");
            ModelState.Remove("FechaRegistro");

            if (ModelState.IsValid)
            {
                db.HistorialTickets.Add(historialTicket);
                db.SaveChanges();
                return RedirectToAction("Index");
            }

            CargarListas(historialTicket);
            return View(historialTicket);
        }

        // ==========================================
        // EDIT
        // ==========================================

        public ActionResult Edit(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            var historialTicket = db.HistorialTickets
                .Include(h => h.Ticket)
                .Include(h => h.Usuario)
                .Include(h => h.Usuario.Role)
                .FirstOrDefault(h => h.HistorialId == id);

            if (historialTicket == null)
                return HttpNotFound();

            if (!PuedeGestionarRegistro(historialTicket))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            CargarListas(historialTicket);
            return View(historialTicket);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit([Bind(Include = "HistorialId,TicketId,UsuarioId,Accion,Detalle,FechaRegistro")] HistorialTicket historialTicket)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            var original = db.HistorialTickets
                .Include(h => h.Ticket)
                .FirstOrDefault(h => h.HistorialId == historialTicket.HistorialId);

            if (original == null)
                return HttpNotFound();

            if (!PuedeGestionarRegistro(original))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            if (EsAdministrador())
            {
                original.TicketId = historialTicket.TicketId;
                original.UsuarioId = historialTicket.UsuarioId;
                original.Accion = historialTicket.Accion;
                original.Detalle = historialTicket.Detalle;
            }
            else
            {
                original.Accion = historialTicket.Accion;
                original.Detalle = historialTicket.Detalle;

                ModelState.Remove("TicketId");
                ModelState.Remove("UsuarioId");
                ModelState.Remove("FechaRegistro");
            }

            if (ModelState.IsValid)
            {
                db.SaveChanges();
                return RedirectToAction("Index");
            }

            CargarListas(original);
            return View(original);
        }

        // ==========================================
        // DELETE
        // ==========================================

        public ActionResult Delete(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            var historialTicket = db.HistorialTickets
                .Include(h => h.Ticket)
                .Include(h => h.Usuario)
                .Include(h => h.Usuario.Role)
                .FirstOrDefault(h => h.HistorialId == id);

            if (historialTicket == null)
                return HttpNotFound();

            if (!PuedeGestionarRegistro(historialTicket))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            return View(historialTicket);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            var historialTicket = db.HistorialTickets
                .Include(h => h.Ticket)
                .FirstOrDefault(h => h.HistorialId == id);

            if (historialTicket == null)
                return HttpNotFound();

            if (!PuedeGestionarRegistro(historialTicket))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            db.HistorialTickets.Remove(historialTicket);
            db.SaveChanges();
            return RedirectToAction("Index");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();

            base.Dispose(disposing);
        }
    }
}