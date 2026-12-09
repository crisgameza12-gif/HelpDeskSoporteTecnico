using System;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web.Mvc;
using HelpDeskSoporteTecnico;

namespace HelpDeskSoporteTecnico.Controllers
{
    public class TicketsController : Controller
    {
        private HelpDeskDBEntities db = new HelpDeskDBEntities();

        // ==========================================
        // MÉTODOS DE CONTROL DE ACCESO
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
            return Session["Rol"] != null
                ? Session["Rol"].ToString().Trim()
                : "";
        }

        private bool EsAdministrador()
        {
            return string.Equals(ObtenerRol(), "Administrador", StringComparison.OrdinalIgnoreCase);
        }

        private bool EsTecnico()
        {
            string rol = ObtenerRol();
            return string.Equals(rol, "Técnico", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rol, "Tecnico", StringComparison.OrdinalIgnoreCase);
        }

        private bool EsSolicitante()
        {
            return string.Equals(ObtenerRol(), "Solicitante", StringComparison.OrdinalIgnoreCase);
        }

        private ActionResult VerificarSesion()
        {
            if (ObtenerUsuarioId() == null)
            {
                return RedirectToAction("Index", "Login");
            }

            return null;
        }

        private void CargarListas(Ticket ticket = null)
        {
            ViewBag.CategoriaId = new SelectList(
                db.Categorias.Where(c => c.Activa),
                "CategoriaId",
                "NombreCategoria",
                ticket != null ? (object)ticket.CategoriaId : null
            );

            ViewBag.SolicitanteId = new SelectList(
                db.Usuarios.Where(u => u.Activo),
                "UsuarioId",
                "NombreCompleto",
                ticket != null ? (object)ticket.SolicitanteId : null
            );

            ViewBag.TecnicoAsignadoId = new SelectList(
                db.Usuarios.Where(u => u.Activo &&
                    (u.Role.NombreRol == "Técnico" || u.Role.NombreRol == "Tecnico")),
                "UsuarioId",
                "NombreCompleto",
                ticket != null ? (object)ticket.TecnicoAsignadoId : null
            );
        }

        // ==========================================
        // LISTADO DE TICKETS
        // ==========================================

        // GET: Tickets
        public ActionResult Index(string estado = null, string prioridad = null, int? tecnicoId = null)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            int usuarioId = ObtenerUsuarioId().Value;

            var tickets = db.Tickets
                .Include(t => t.Categoria)
                .Include(t => t.Usuario)
                .Include(t => t.Usuario1)
                .AsQueryable();

            if (EsAdministrador())
            {
                // El administrador puede ver todos.
            }
            else if (EsTecnico())
            {
                // El técnico solo ve los tickets asignados.
                tickets = tickets.Where(t => t.TecnicoAsignadoId == usuarioId);
            }
            else if (EsSolicitante())
            {
                // El solicitante solo ve sus propios tickets.
                tickets = tickets.Where(t => t.SolicitanteId == usuarioId);
            }
            else
            {
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            if (!string.IsNullOrWhiteSpace(estado))
            {
                tickets = tickets.Where(t => t.Estado == estado);
            }

            if (!string.IsNullOrWhiteSpace(prioridad))
            {
                tickets = tickets.Where(t => t.Prioridad == prioridad);
            }

            if (tecnicoId.HasValue)
            {
                tickets = tickets.Where(t => t.TecnicoAsignadoId == tecnicoId.Value);
            }

            ViewBag.CategoriasNombres = db.Categorias
                .ToDictionary(c => c.CategoriaId, c => c.NombreCategoria);

            ViewBag.UsuariosNombres = db.Usuarios
                .ToDictionary(u => u.UsuarioId, u => u.NombreCompleto);

            ViewBag.EstadoFiltro = estado;
            ViewBag.PrioridadFiltro = prioridad;
            ViewBag.TecnicoFiltro = tecnicoId;
            ViewBag.TecnicosLista = new SelectList(
                db.Usuarios.Where(u => u.Activo &&
                    (u.Role.NombreRol == "Técnico" || u.Role.NombreRol == "Tecnico")),
                "UsuarioId",
                "NombreCompleto",
                tecnicoId
            );

            return View(tickets.OrderBy(t => t.TicketId).ToList());
        }

        // ==========================================
        // DETALLES DEL TICKET
        // ==========================================

        // GET: Tickets/Details/5
        public ActionResult Details(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Ticket ticket = db.Tickets
                .Include(t => t.Categoria)
                .Include(t => t.Usuario)
                .Include(t => t.Usuario1)
                .FirstOrDefault(t => t.TicketId == id);

            if (ticket == null)
                return HttpNotFound();

            if (!PuedeConsultar(ticket))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            return View(ticket);
        }

        // ==========================================
        // CREAR TICKET
        // ==========================================

        // GET: Tickets/Create
        public ActionResult Create()
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (!EsAdministrador() && !EsSolicitante())
            {
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            CargarListas();
            return View();
        }

        // POST: Tickets/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create(Ticket ticket)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            int usuarioId = ObtenerUsuarioId().Value;

            if (!EsAdministrador() && !EsSolicitante())
            {
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            if (EsSolicitante())
            {
                ticket.SolicitanteId = usuarioId;
                ticket.Estado = "Abierto";
                ticket.Resolucion = null;
                ticket.FechaCreacion = DateTime.Now;
                ticket.FechaActualizacion = DateTime.Now;
                ticket.FechaCierre = null;

                ModelState.Remove("SolicitanteId");
                ModelState.Remove("Estado");
                ModelState.Remove("Resolucion");
                ModelState.Remove("FechaCreacion");
            }

            if (EsAdministrador())
            {
                bool solicitanteValido = db.Usuarios.Any(u =>
                    u.UsuarioId == ticket.SolicitanteId &&
                    u.Activo);

                if (!solicitanteValido)
                {
                    ModelState.AddModelError(
                        "SolicitanteId",
                        "Seleccione un solicitante válido.");
                }
            }

            // Validar técnico asignado para Administrador o Solicitante
            if (ticket.TecnicoAsignadoId.HasValue)
            {
                bool tecnicoValido = db.Usuarios.Any(u =>
                    u.UsuarioId == ticket.TecnicoAsignadoId.Value &&
                    u.Activo &&
                    (u.Role.NombreRol == "Técnico" || u.Role.NombreRol == "Tecnico"));

                if (!tecnicoValido)
                {
                    ModelState.AddModelError(
                        "TecnicoAsignadoId",
                        "Seleccione un técnico válido.");
                }
            }

            if (ModelState.IsValid)
            {
                if (ticket.FechaCreacion == default(DateTime))
                {
                    ticket.FechaCreacion = DateTime.Now;
                }

                ticket.FechaActualizacion = DateTime.Now;
                ticket.FechaCierre = null;

                if (string.IsNullOrWhiteSpace(ticket.Estado))
                {
                    ticket.Estado = "Abierto";
                }

                db.Tickets.Add(ticket);
                db.SaveChanges();

                return RedirectToAction("Index");
            }

            CargarListas(ticket);
            return View(ticket);
        }

        // ==========================================
        // EDITAR TICKET
        // ==========================================

        // GET: Tickets/Edit/5
        public ActionResult Edit(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Ticket ticket = db.Tickets.Find(id);
            if (ticket == null)
                return HttpNotFound();

            if (!PuedeModificar(ticket))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            CargarListas(ticket);
            return View(ticket);
        }

        // POST: Tickets/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit(Ticket ticket)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            Ticket ticketOriginal = db.Tickets.Find(ticket.TicketId);
            if (ticketOriginal == null)
                return HttpNotFound();

            if (!PuedeModificar(ticketOriginal))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            if (EsAdministrador())
            {
                ticketOriginal.Titulo = ticket.Titulo;
                ticketOriginal.Descripcion = ticket.Descripcion;
                ticketOriginal.CategoriaId = ticket.CategoriaId;
                ticketOriginal.Prioridad = ticket.Prioridad;
                ticketOriginal.Estado = ticket.Estado;
                ticketOriginal.SolicitanteId = ticket.SolicitanteId;
                ticketOriginal.TecnicoAsignadoId = ticket.TecnicoAsignadoId;
                ticketOriginal.Resolucion = ticket.Resolucion;
            }
            else if (EsTecnico())
            {
                string[] estadosPermitidos =
                {
                    "Abierto",
                    "En proceso",
                    "Resuelto",
                    "Cerrado"
                };

                if (!estadosPermitidos.Contains(ticket.Estado))
                {
                    ModelState.AddModelError(
                        "Estado",
                        "Seleccione un estado válido.");
                }
                else
                {
                    ticketOriginal.Estado = ticket.Estado;
                    ticketOriginal.Resolucion = ticket.Resolucion;
                }

                ModelState.Remove("Titulo");
                ModelState.Remove("Descripcion");
                ModelState.Remove("CategoriaId");
                ModelState.Remove("Prioridad");
                ModelState.Remove("SolicitanteId");
                ModelState.Remove("TecnicoAsignadoId");
            }
            else if (EsSolicitante())
            {
                ticketOriginal.Titulo = ticket.Titulo;
                ticketOriginal.Descripcion = ticket.Descripcion;
                ticketOriginal.CategoriaId = ticket.CategoriaId;
                ticketOriginal.Prioridad = ticket.Prioridad;
                ticketOriginal.TecnicoAsignadoId = ticket.TecnicoAsignadoId;

                ModelState.Remove("Estado");
                ModelState.Remove("SolicitanteId");
                ModelState.Remove("Resolucion");
                ModelState.Remove("FechaCreacion");
            }

            if ((EsAdministrador() || EsSolicitante()) && ticket.TecnicoAsignadoId.HasValue)
            {
                bool tecnicoValido = db.Usuarios.Any(u =>
                    u.UsuarioId == ticket.TecnicoAsignadoId.Value &&
                    u.Activo &&
                    (u.Role.NombreRol == "Técnico" || u.Role.NombreRol == "Tecnico"));

                if (!tecnicoValido)
                {
                    ModelState.AddModelError(
                        "TecnicoAsignadoId",
                        "Seleccione un técnico válido.");
                }
            }

            if (ModelState.IsValid)
            {
                ticketOriginal.FechaActualizacion = DateTime.Now;

                if (ticketOriginal.Estado == "Resuelto" ||
                    ticketOriginal.Estado == "Cerrado")
                {
                    if (ticketOriginal.FechaCierre == null)
                        ticketOriginal.FechaCierre = DateTime.Now;
                }
                else
                {
                    ticketOriginal.FechaCierre = null;
                }

                db.SaveChanges();
                return RedirectToAction("Index");
            }

            CargarListas(ticketOriginal);
            return View(ticketOriginal);
        }

        // ==========================================
        // ELIMINAR TICKET
        // ==========================================

        // GET: Tickets/Delete/5
        public ActionResult Delete(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Ticket ticket = db.Tickets
                .Include(t => t.Categoria)
                .Include(t => t.Usuario)
                .Include(t => t.Usuario1)
                .FirstOrDefault(t => t.TicketId == id);

            if (ticket == null)
                return HttpNotFound();

            if (!PuedeEliminar(ticket))
            {
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            return View(ticket);
        }

        // POST: Tickets/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            Ticket ticket = db.Tickets.Find(id);
            if (ticket == null)
                return HttpNotFound();

            if (!PuedeEliminar(ticket))
            {
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);
            }

            var comentariosTicket = db.Comentarios.Where(c => c.TicketId == id).ToList();
            if (comentariosTicket.Any())
            {
                db.Comentarios.RemoveRange(comentariosTicket);
            }

            db.Tickets.Remove(ticket);
            db.SaveChanges();

            return RedirectToAction("Index");
        }

        // ==========================================
        // VALIDACIÓN DE PERMISOS
        // ==========================================

        private bool PuedeConsultar(Ticket ticket)
        {
            int usuarioId = ObtenerUsuarioId().Value;

            if (EsAdministrador())
                return true;

            if (EsTecnico())
                return ticket.TecnicoAsignadoId == usuarioId;

            if (EsSolicitante())
                return ticket.SolicitanteId == usuarioId;

            return false;
        }

        private bool PuedeModificar(Ticket ticket)
        {
            int usuarioId = ObtenerUsuarioId().Value;

            if (EsAdministrador())
                return true;

            if (EsTecnico())
                return ticket.TecnicoAsignadoId == usuarioId;

            if (EsSolicitante())
                return ticket.SolicitanteId == usuarioId &&
                       string.Equals(ticket.Estado, "Abierto", StringComparison.OrdinalIgnoreCase);

            return false;
        }

        private bool PuedeEliminar(Ticket ticket)
        {
            int usuarioId = ObtenerUsuarioId().Value;

            if (EsAdministrador())
                return true;

            if (EsSolicitante())
                return ticket.SolicitanteId == usuarioId &&
                       string.Equals(ticket.Estado, "Abierto", StringComparison.OrdinalIgnoreCase);

            return false;
        }

        // ==========================================
        // LIBERAR RECURSOS
        // ==========================================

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