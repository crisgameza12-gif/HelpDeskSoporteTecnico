using System;
using System.Data.Entity;
using System.Linq;
using System.Net;
using System.Web.Mvc;
using HelpDeskSoporteTecnico;

namespace HelpDeskSoporteTecnico.Controllers
{
    public class ComentariosController : Controller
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

        // ==========================================
        // VERIFICAR SESIÓN
        // ==========================================

        private ActionResult VerificarSesion()
        {
            if (ObtenerUsuarioId() == null)
                return RedirectToAction("Index", "Login");

            if (!EsAdministrador() && !EsTecnico() && !EsSolicitante())
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            return null;
        }

        // ==========================================
        // TICKETS PERMITIDOS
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

        // ==========================================
        // VERIFICAR ACCESO AL COMENTARIO
        // ==========================================

        private bool PuedeAccederComentario(Comentario comentario)
        {
            if (comentario == null)
                return false;

            if (EsAdministrador())
                return true;

            int? usuarioId = ObtenerUsuarioId();
            if (usuarioId == null || comentario.Ticket == null)
                return false;

            if (EsTecnico())
                return comentario.Ticket.TecnicoAsignadoId == usuarioId.Value;

            if (EsSolicitante())
                return comentario.Ticket.SolicitanteId == usuarioId.Value;

            return false;
        }

        // ==========================================
        // VERIFICAR SI PUEDE EDITAR O ELIMINAR
        // ==========================================

        private bool PuedeGestionarComentarioPropio(Comentario comentario)
        {
            if (comentario == null)
                return false;

            // Administrador puede gestionar todos
            if (EsAdministrador())
                return true;

            int? usuarioId = ObtenerUsuarioId();
            if (usuarioId == null)
                return false;

            // Técnico y Solicitante únicamente sus propios comentarios
            return comentario.UsuarioId == usuarioId.Value && PuedeAccederComentario(comentario);
        }

        // ==========================================
        // CARGAR LISTAS
        // ==========================================

        private void CargarListas(Comentario comentario = null)
        {
            var tickets = ObtenerTicketsPermitidos()
                .OrderByDescending(t => t.FechaCreacion)
                .ToList();

            ViewBag.TicketId = new SelectList(
                tickets,
                "TicketId",
                "Titulo",
                comentario != null ? (object)comentario.TicketId : null
            );

            ViewBag.UsuarioId = new SelectList(
                db.Usuarios
                    .Where(u => u.Activo)
                    .OrderBy(u => u.NombreCompleto)
                    .ToList(),
                "UsuarioId",
                "NombreCompleto",
                comentario != null ? (object)comentario.UsuarioId : null
            );

            ViewBag.EsAdministrador = EsAdministrador();
        }

        // ==========================================
        // INDEX - LISTAR COMENTARIOS
        // ==========================================

        public ActionResult Index()
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            var comentarios = db.Comentarios
                .Include(c => c.Ticket)
                .Include(c => c.Usuario)
                .Include(c => c.Usuario.Role)
                .AsQueryable();

            if (!EsAdministrador())
            {
                int usuarioId = ObtenerUsuarioId().Value;

                if (EsTecnico())
                    comentarios = comentarios.Where(c => c.Ticket.TecnicoAsignadoId == usuarioId);
                else if (EsSolicitante())
                    comentarios = comentarios.Where(c => c.Ticket.SolicitanteId == usuarioId);
            }

            ViewBag.UsuarioActualId = ObtenerUsuarioId();
            ViewBag.EsAdministrador = EsAdministrador();

            return View(
                comentarios
                    .OrderByDescending(c => c.FechaCreacion)
                    .ToList()
            );
        }

        // ==========================================
        // DETAILS - DETALLES
        // ==========================================

        public ActionResult Details(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Comentario comentario = db.Comentarios
                .Include(c => c.Ticket)
                .Include(c => c.Usuario)
                .Include(c => c.Usuario.Role)
                .FirstOrDefault(c => c.ComentarioId == id);

            if (comentario == null)
                return HttpNotFound();

            if (!PuedeAccederComentario(comentario))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            ViewBag.PuedeGestionar = PuedeGestionarComentarioPropio(comentario);

            return View(comentario);
        }

        // ==========================================
        // CREATE - MOSTRAR FORMULARIO
        // ==========================================

        public ActionResult Create()
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            CargarListas();
            return View();
        }

        // ==========================================
        // CREATE - GUARDAR COMENTARIO
        // ==========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Create([Bind(Include = "ComentarioId,TicketId,Contenido")] Comentario comentario)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            int usuarioId = ObtenerUsuarioId().Value;

            bool ticketPermitido = ObtenerTicketsPermitidos()
                .Any(t => t.TicketId == comentario.TicketId);

            if (!ticketPermitido)
            {
                ModelState.AddModelError("TicketId", "No tiene permiso para seleccionar este ticket.");
            }

            comentario.UsuarioId = usuarioId;
            comentario.FechaCreacion = DateTime.Now;

            ModelState.Remove("UsuarioId");
            ModelState.Remove("FechaCreacion");

            if (ModelState.IsValid)
            {
                db.Comentarios.Add(comentario);
                db.SaveChanges();
                return RedirectToAction("Index");
            }

            CargarListas(comentario);
            return View(comentario);
        }

        // ==========================================
        // EDIT - MOSTRAR FORMULARIO
        // ==========================================

        public ActionResult Edit(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Comentario comentario = db.Comentarios
                .Include(c => c.Ticket)
                .Include(c => c.Usuario)
                .Include(c => c.Usuario.Role)
                .FirstOrDefault(c => c.ComentarioId == id);

            if (comentario == null)
                return HttpNotFound();

            if (!PuedeGestionarComentarioPropio(comentario))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            CargarListas(comentario);
            return View(comentario);
        }

        // ==========================================
        // EDIT - ACTUALIZAR COMENTARIO
        // ==========================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Edit([Bind(Include = "ComentarioId,TicketId,UsuarioId,Contenido,FechaCreacion")] Comentario comentario)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (comentario == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Comentario original = db.Comentarios
                .Include(c => c.Ticket)
                .Include(c => c.Usuario)
                .Include(c => c.Usuario.Role)
                .FirstOrDefault(c => c.ComentarioId == comentario.ComentarioId);

            if (original == null)
                return HttpNotFound();

            if (!PuedeGestionarComentarioPropio(original))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            if (EsAdministrador())
            {
                bool ticketExiste = db.Tickets.Any(t => t.TicketId == comentario.TicketId);
                bool usuarioExiste = db.Usuarios.Any(u => u.UsuarioId == comentario.UsuarioId);

                if (!ticketExiste)
                    ModelState.AddModelError("TicketId", "Seleccione un ticket válido.");

                if (!usuarioExiste)
                    ModelState.AddModelError("UsuarioId", "Seleccione un usuario válido.");

                if (ModelState.IsValid)
                {
                    original.TicketId = comentario.TicketId;
                    original.UsuarioId = comentario.UsuarioId;
                    original.Contenido = comentario.Contenido;

                    if (comentario.FechaCreacion != default(DateTime))
                        original.FechaCreacion = comentario.FechaCreacion;
                }
            }
            else
            {
                // Técnico y Solicitante solo pueden modificar el contenido
                original.Contenido = comentario.Contenido;

                ModelState.Remove("TicketId");
                ModelState.Remove("UsuarioId");
                ModelState.Remove("FechaCreacion");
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
        // DELETE - MOSTRAR CONFIRMACIÓN
        // ==========================================

        public ActionResult Delete(int? id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            if (id == null)
                return new HttpStatusCodeResult(HttpStatusCode.BadRequest);

            Comentario comentario = db.Comentarios
                .Include(c => c.Ticket)
                .Include(c => c.Usuario)
                .Include(c => c.Usuario.Role)
                .FirstOrDefault(c => c.ComentarioId == id);

            if (comentario == null)
                return HttpNotFound();

            if (!PuedeGestionarComentarioPropio(comentario))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            return View(comentario);
        }

        // ==========================================
        // DELETE - ELIMINAR COMENTARIO
        // ==========================================

        [HttpPost]
        [ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public ActionResult DeleteConfirmed(int id)
        {
            var acceso = VerificarSesion();
            if (acceso != null)
                return acceso;

            Comentario comentario = db.Comentarios
                .Include(c => c.Ticket)
                .FirstOrDefault(c => c.ComentarioId == id);

            if (comentario == null)
                return HttpNotFound();

            if (!PuedeGestionarComentarioPropio(comentario))
                return new HttpStatusCodeResult(HttpStatusCode.Forbidden);

            db.Comentarios.Remove(comentario);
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