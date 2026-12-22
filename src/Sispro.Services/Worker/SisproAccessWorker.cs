using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Sispro.AccessWorker
{
    internal sealed class ProviderRow
    {
        public int IdProv;
        public string RawNombre;
        public string Nombre;
        public string Direccion;
        public string Telefono;
        public string Fax;
        public string Correo;
        public int CantidadOts;
    }

    internal sealed class WorkerException : Exception
    {
        public string ErrorKind { get; private set; }

        public WorkerException(string errorKind, string message)
            : base(message)
        {
            ErrorKind = errorKind;
        }
    }

    internal static class Program
    {
        private const int MaxNombre = 50;
        private const int MaxDireccion = 100;
        private const int MaxTelefono = 50;
        private const int MaxFax = 50;
        private const int MaxCorreo = 50;

        [DllImport("odbccp32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SQLConfigDataSourceW(IntPtr hwndParent, int fRequest, string lpszDriver, string lpszAttributes);

        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer
        {
            MaxJsonLength = 64 * 1024 * 1024
        };

        private static int Main(string[] args)
        {
            Console.InputEncoding = Encoding.UTF8;
            Console.OutputEncoding = Encoding.UTF8;

            string line;
            while ((line = Console.In.ReadLine()) != null)
            {
                if (line.Trim().Length == 0)
                {
                    continue;
                }

                Dictionary<string, object> response;
                bool shouldExit = false;
                try
                {
                    Dictionary<string, object> req = Json.Deserialize<Dictionary<string, object>>(line);
                    if (req == null)
                    {
                        throw new WorkerException("Argument", "Solicitud JSON vacía.");
                    }

                    string cmd = GetString(req, "cmd").ToLowerInvariant();
                    if (cmd == "exit")
                    {
                        shouldExit = true;
                        response = Ok();
                    }
                    else if (cmd == "ping")
                    {
                        response = Ok();
                        response["pid"] = Process.GetCurrentProcess().Id;
                    }
                    else if (cmd == "list_providers")
                    {
                        response = HandleListProviders(req);
                    }
                    else if (cmd == "inspect_health")
                    {
                        response = HandleInspectHealth(req);
                    }
                    else if (cmd == "get_provider_ots")
                    {
                        response = HandleGetProviderOts(req);
                    }
                    else if (cmd == "create_provider")
                    {
                        response = HandleCreateProvider(req);
                    }
                    else if (cmd == "update_provider")
                    {
                        response = HandleUpdateProvider(req);
                    }
                    else if (cmd == "delete_provider")
                    {
                        response = HandleDeleteProvider(req);
                    }
                    else if (cmd == "reassign_work_orders")
                    {
                        response = HandleReassignWorkOrders(req);
                    }
                    else if (cmd == "sanitize")
                    {
                        response = HandleSanitize(req);
                    }
                    else if (cmd == "read_snapshot")
                    {
                        response = HandleReadSnapshot(req);
                    }
                    else if (cmd == "create_test_mdb")
                    {
                        response = HandleCreateTestMdb(req);
                    }
                    else
                    {
                        throw new WorkerException("Argument", "Comando Access no soportado: " + cmd);
                    }
                }
                catch (WorkerException wex)
                {
                    response = Fail(wex.ErrorKind, wex.Message);
                }
                catch (OleDbException oex)
                {
                    response = Fail("OleDb", TranslateOleDbError(oex));
                }
                catch (Exception ex)
                {
                    response = Fail("General", ex.Message);
                }

                Console.Out.WriteLine(Json.Serialize(response));
                Console.Out.Flush();

                if (shouldExit)
                {
                    break;
                }
            }

            return 0;
        }

        private static Dictionary<string, object> Ok()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["ok"] = true;
            return d;
        }

        private static Dictionary<string, object> Fail(string kind, string message)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["ok"] = false;
            d["errorKind"] = kind;
            d["error"] = message;
            return d;
        }

        private static Dictionary<string, object> HandleListProviders(Dictionary<string, object> req)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string mdbPath = RequireExistingMdbPath(req);
            string filter = GetString(req, "filter").Trim();
            long fileSize = new FileInfo(mdbPath).Length;
            string providerUsed = string.Empty;

            List<ProviderRow> all = ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                Dictionary<int, int> otCounts = LoadOtCounts(conn);
                return LoadProviders(conn, otCounts);
            });

            Dictionary<string, int> nameCounts = CountNormalizedNames(all);
            List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();
            int maxId = 0;

            for (int i = 0; i < all.Count; i++)
            {
                ProviderRow p = all[i];
                if (p.IdProv > maxId)
                {
                    maxId = p.IdProv;
                }

                if (filter.Length > 0 && !MatchesFilter(p, filter))
                {
                    continue;
                }

                bool isDup = IsDuplicate(nameCounts, p.Nombre);
                items.Add(ToDto(p, isDup));
            }

            Dictionary<string, object> resp = Ok();
            resp["mdbPath"] = mdbPath;
            resp["fileSizeBytes"] = fileSize;
            resp["oleDbProviderUsed"] = providerUsed;
            resp["queryElapsedMs"] = sw.ElapsedMilliseconds;
            resp["maxIdProv"] = maxId;
            resp["providers"] = items;
            return resp;
        }

        private static Dictionary<string, object> HandleInspectHealth(Dictionary<string, object> req)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string mdbPath = RequireExistingMdbPath(req);
            long fileSize = new FileInfo(mdbPath).Length;
            string providerUsed = string.Empty;

            List<ProviderRow> providers = null;
            int totalWorkOrders = 0;
            int corruptZeroOtRows = 0;
            int orphanOtProviders = 0;
            int duplicateNumeroOtGroups = 0;
            int totalDetails = 0;
            int totalRequesters = 0;

            ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                Dictionary<int, int> otCounts = new Dictionary<int, int>();
                HashSet<int> seenNumeroOt = new HashSet<int>();
                HashSet<int> dupNumeroOt = new HashSet<int>();

                using (OleDbCommand cmd = new OleDbCommand("SELECT [id_ot], [n_ot], [id_prov] FROM [OT_PROV]", conn))
                using (OleDbDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        totalWorkOrders++;
                        int idOt = ReadInt(r, 0);
                        int nOt = ReadInt(r, 1);
                        int idProv = ReadInt(r, 2);

                        if (idOt == 0 && idProv == 0 && nOt == 0)
                        {
                            corruptZeroOtRows++;
                        }

                        if (idProv > 0)
                        {
                            int cur;
                            otCounts[idProv] = otCounts.TryGetValue(idProv, out cur) ? cur + 1 : 1;
                        }

                        if (nOt > 0)
                        {
                            if (!seenNumeroOt.Add(nOt))
                            {
                                dupNumeroOt.Add(nOt);
                            }
                        }
                    }
                }

                duplicateNumeroOtGroups = dupNumeroOt.Count;
                providers = LoadProviders(conn, otCounts);

                HashSet<int> providerIds = new HashSet<int>();
                for (int i = 0; i < providers.Count; i++)
                {
                    providerIds.Add(providers[i].IdProv);
                }

                foreach (KeyValuePair<int, int> kv in otCounts)
                {
                    if (!providerIds.Contains(kv.Key))
                    {
                        orphanOtProviders += kv.Value;
                    }
                }

                totalDetails = ExecuteCount(conn, "SELECT COUNT(*) FROM [Detalle_ot]");
                totalRequesters = ExecuteCount(conn, "SELECT COUNT(*) FROM [Solicitante]");
                return true;
            });

            HashSet<int> uniqueIds = new HashSet<int>();
            Dictionary<string, List<ProviderRow>> byName = new Dictionary<string, List<ProviderRow>>(StringComparer.OrdinalIgnoreCase);
            int maxId = 0;
            int withoutOts = 0;

            for (int i = 0; i < providers.Count; i++)
            {
                ProviderRow p = providers[i];
                uniqueIds.Add(p.IdProv);
                if (p.IdProv > maxId)
                {
                    maxId = p.IdProv;
                }

                if (p.CantidadOts == 0)
                {
                    withoutOts++;
                }

                string key = p.Nombre.ToUpperInvariant();
                List<ProviderRow> grp;
                if (!byName.TryGetValue(key, out grp))
                {
                    grp = new List<ProviderRow>();
                    byName[key] = grp;
                }
                grp.Add(p);
            }

            List<Dictionary<string, object>> duplicates = new List<Dictionary<string, object>>();
            Dictionary<string, int> nameCounts = CountNormalizedNames(providers);
            List<Dictionary<string, object>> allProviderDtos = new List<Dictionary<string, object>>();
            for (int i = 0; i < providers.Count; i++)
            {
                ProviderRow p = providers[i];
                allProviderDtos.Add(ToDto(p, IsDuplicate(nameCounts, p.Nombre)));
            }

            foreach (KeyValuePair<string, List<ProviderRow>> kv in byName)
            {
                if (kv.Value.Count > 1)
                {
                    List<Dictionary<string, object>> recList = new List<Dictionary<string, object>>();
                    for (int i = 0; i < kv.Value.Count; i++)
                    {
                        recList.Add(ToDto(kv.Value[i], true));
                    }

                    Dictionary<string, object> dupObj = new Dictionary<string, object>();
                    dupObj["normalizedName"] = kv.Value[0].Nombre;
                    dupObj["records"] = recList;
                    duplicates.Add(dupObj);
                }
            }

            Dictionary<string, object> resp = Ok();
            resp["mdbPath"] = mdbPath;
            resp["fileSizeBytes"] = fileSize;
            resp["oleDbProviderUsed"] = providerUsed;
            resp["queryElapsedMs"] = sw.ElapsedMilliseconds;
            resp["totalProviders"] = providers.Count;
            resp["uniqueProviderIds"] = uniqueIds.Count;
            resp["maxIdProv"] = maxId;
            resp["nextSuggestedIdProv"] = maxId + 1;
            resp["totalWorkOrders"] = totalWorkOrders;
            resp["totalWorkOrderDetails"] = totalDetails;
            resp["totalRequesters"] = totalRequesters;
            resp["duplicateProviders"] = duplicates;
            resp["providers"] = allProviderDtos;
            resp["corruptZeroOtRows"] = corruptZeroOtRows;
            resp["orphanWorkOrderProviders"] = orphanOtProviders;
            resp["duplicateNumeroOtGroups"] = duplicateNumeroOtGroups;
            resp["providersWithoutWorkOrdersCount"] = withoutOts;
            return resp;
        }

        private static Dictionary<string, object> HandleGetProviderOts(Dictionary<string, object> req)
        {
            string mdbPath = RequireExistingMdbPath(req);
            int idProv = GetInt(req, "idProv");
            int maxRows = GetInt(req, "maxRows");
            if (maxRows <= 0)
            {
                maxRows = 250;
            }

            string providerUsed = string.Empty;
            List<Dictionary<string, object>> items = ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                Dictionary<int, string> solicitantes = new Dictionary<int, string>();
                using (OleDbCommand scmd = new OleDbCommand("SELECT [id_sol], [alias], [nombre_sol], [ape_pat_sol] FROM [Solicitante]", conn))
                using (OleDbDataReader sr = scmd.ExecuteReader())
                {
                    while (sr.Read())
                    {
                        int idSol = ReadInt(sr, 0);
                        string alias = ReadStr(sr, 1);
                        string nom = ReadStr(sr, 2);
                        string ape = ReadStr(sr, 3);
                        string full = (nom + " " + ape).Trim();
                        string display = full.Length > 0
                            ? (alias.Length > 0 ? full + " (" + alias + ")" : full)
                            : alias;
                        if (idSol > 0)
                        {
                            solicitantes[idSol] = display;
                        }
                    }
                }

                List<Dictionary<string, object>> otRows = new List<Dictionary<string, object>>();
                List<int> otIds = new List<int>();
                using (OleDbCommand ocmd = new OleDbCommand(
                    "SELECT [id_ot], [n_ot], [fecha_ot], [id_sol], [guia_des_ot], [activo] FROM [OT_PROV] WHERE [id_prov] = ? ORDER BY [fecha_ot] DESC, [n_ot] DESC",
                    conn))
                {
                    AddIntParam(ocmd, "@p1", idProv);
                    using (OleDbDataReader or = ocmd.ExecuteReader())
                    {
                        while (or.Read() && otRows.Count < maxRows)
                        {
                            int idOt = ReadInt(or, 0);
                            int nOt = ReadInt(or, 1);
                            string fechaIso = ReadDateIso(or, 2);
                            int idSol = ReadInt(or, 3);
                            int guia = ReadInt(or, 4);
                            int activoVal = ReadInt(or, 5);
                            string solName;
                            if (!solicitantes.TryGetValue(idSol, out solName))
                            {
                                solName = idSol > 0 ? "ID #" + idSol : string.Empty;
                            }

                            Dictionary<string, object> row = new Dictionary<string, object>();
                            row["idOt"] = idOt;
                            row["numeroOt"] = nOt;
                            row["fecha"] = fechaIso;
                            row["solicitante"] = solName;
                            row["guiaDespacho"] = guia;
                            row["activoFlag"] = activoVal == 1 || activoVal == -1;
                            row["cantidadItems"] = 0;
                            row["detalle"] = string.Empty;
                            otRows.Add(row);
                            if (idOt > 0)
                            {
                                otIds.Add(idOt);
                            }
                        }
                    }
                }

                if (otIds.Count > 0)
                {
                    Dictionary<int, int> qtyByOt = new Dictionary<int, int>();
                    Dictionary<int, string> firstDetByOt = new Dictionary<int, string>();
                    for (int offset = 0; offset < otIds.Count; offset += 100)
                    {
                        int count = Math.Min(100, otIds.Count - offset);
                        StringBuilder inList = new StringBuilder();
                        for (int k = 0; k < count; k++)
                        {
                            if (k > 0)
                            {
                                inList.Append(",");
                            }
                            inList.Append("?");
                        }

                        string sql = "SELECT [id_ot], [cantidad_det], [detalle_ot] FROM [Detalle_ot] WHERE [id_ot] IN (" + inList + ") ORDER BY [id_ot], [Id_Det]";
                        using (OleDbCommand dcmd = new OleDbCommand(sql, conn))
                        {
                            for (int k = 0; k < count; k++)
                            {
                                AddIntParam(dcmd, "@id" + k, otIds[offset + k]);
                            }

                            using (OleDbDataReader dr = dcmd.ExecuteReader())
                            {
                                while (dr.Read())
                                {
                                    int dOtId = ReadInt(dr, 0);
                                    int qty = ReadInt(dr, 1);
                                    string det = ReadStr(dr, 2);

                                    int curQty;
                                    qtyByOt[dOtId] = qtyByOt.TryGetValue(dOtId, out curQty) ? curQty + qty : qty;

                                    if (!firstDetByOt.ContainsKey(dOtId) && det.Length > 0)
                                    {
                                        firstDetByOt[dOtId] = det;
                                    }
                                }
                            }
                        }
                    }

                    for (int i = 0; i < otRows.Count; i++)
                    {
                        int idOt = Convert.ToInt32(otRows[i]["idOt"], CultureInfo.InvariantCulture);
                        int qty;
                        if (qtyByOt.TryGetValue(idOt, out qty))
                        {
                            otRows[i]["cantidadItems"] = qty;
                        }
                        string det;
                        if (firstDetByOt.TryGetValue(idOt, out det))
                        {
                            otRows[i]["detalle"] = det;
                        }
                    }
                }

                return otRows;
            });

            Dictionary<string, object> resp = Ok();
            resp["workOrders"] = items;
            return resp;
        }

        private static Dictionary<string, object> HandleCreateProvider(Dictionary<string, object> req)
        {
            string mdbPath = RequireExistingMdbPath(req);
            string nombre = ValidateAndTrim(GetString(req, "nombre"), "nombre", MaxNombre, required: true);
            string direccion = ValidateAndTrim(GetString(req, "direccion"), "dirección", MaxDireccion, required: false);
            string telefono = ValidateAndTrim(GetString(req, "telefono"), "teléfono", MaxTelefono, required: false);
            string fax = ValidateAndTrim(GetString(req, "fax"), "fax", MaxFax, required: false);
            string correo = ValidateAndTrim(GetString(req, "correo"), "correo", MaxCorreo, required: false);

            string providerUsed = string.Empty;
            ProviderRow created = ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                using (OleDbTransaction tx = conn.BeginTransaction())
                {
                    List<ProviderRow> existing = LoadProviders(conn, null, tx);
                    int maxId = 0;
                    for (int i = 0; i < existing.Count; i++)
                    {
                        if (existing[i].IdProv > maxId)
                        {
                            maxId = existing[i].IdProv;
                        }

                        if (string.Equals(existing[i].Nombre, nombre, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new WorkerException("InvalidOperation",
                                "Ya existe un proveedor en Access con el nombre '" + existing[i].Nombre + "' (ID #" + existing[i].IdProv + ").");
                        }
                    }

                    int nextId = maxId + 1;
                    using (OleDbCommand ins = new OleDbCommand(
                        "INSERT INTO [Proveedores] ([id_prov], [nom_prov], [dir_prov], [fono_prov], [fax_prov], [mail_prov]) VALUES (?, ?, ?, ?, ?, ?)",
                        conn, tx))
                    {
                        AddIntParam(ins, "@id", nextId);
                        AddTextParam(ins, "@nom", nombre, MaxNombre);
                        AddTextParam(ins, "@dir", direccion, MaxDireccion);
                        AddTextParam(ins, "@fon", telefono, MaxTelefono);
                        AddTextParam(ins, "@fax", fax, MaxFax);
                        AddTextParam(ins, "@mail", correo, MaxCorreo);
                        ins.ExecuteNonQuery();
                    }

                    tx.Commit();
                    ProviderRow row = new ProviderRow
                    {
                        IdProv = nextId,
                        RawNombre = nombre,
                        Nombre = nombre,
                        Direccion = direccion,
                        Telefono = telefono,
                        Fax = fax,
                        Correo = correo,
                        CantidadOts = 0
                    };
                    return row;
                }
            });

            Dictionary<string, object> resp = Ok();
            resp["provider"] = ToDto(created, false);
            return resp;
        }

        private static Dictionary<string, object> HandleUpdateProvider(Dictionary<string, object> req)
        {
            string mdbPath = RequireExistingMdbPath(req);
            int idProv = GetInt(req, "idProv");
            if (idProv <= 0)
            {
                throw new WorkerException("Argument", "El ID del proveedor en Access debe ser mayor que cero.");
            }

            string originalNombre = GetString(req, "originalNombre");
            string nombre = ValidateAndTrim(GetString(req, "nombre"), "nombre", MaxNombre, required: true);
            string direccion = ValidateAndTrim(GetString(req, "direccion"), "dirección", MaxDireccion, required: false);
            string telefono = ValidateAndTrim(GetString(req, "telefono"), "teléfono", MaxTelefono, required: false);
            string fax = ValidateAndTrim(GetString(req, "fax"), "fax", MaxFax, required: false);
            string correo = ValidateAndTrim(GetString(req, "correo"), "correo", MaxCorreo, required: false);

            string providerUsed = string.Empty;
            ProviderRow updated = ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                using (OleDbTransaction tx = conn.BeginTransaction())
                {
                    List<ProviderRow> all = LoadProviders(conn, null, tx);
                    ProviderRow target = null;
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i].IdProv == idProv &&
                            (string.IsNullOrEmpty(originalNombre) || string.Equals(all[i].RawNombre, originalNombre, StringComparison.Ordinal)))
                        {
                            target = all[i];
                            break;
                        }
                    }

                    if (target == null)
                    {
                        for (int i = 0; i < all.Count; i++)
                        {
                            if (all[i].IdProv == idProv)
                            {
                                throw new WorkerException("Concurrency",
                                    "El proveedor ID #" + idProv + " fue modificado externamente en Access (nombre actual: '" + all[i].Nombre + "'). Recargue la lista antes de guardar.");
                            }
                        }

                        throw new WorkerException("Concurrency",
                            "El proveedor ID #" + idProv + " ya no existe en la base de datos Access.");
                    }

                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i].IdProv != idProv && string.Equals(all[i].Nombre, nombre, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new WorkerException("InvalidOperation",
                                "Ya existe otro proveedor en Access con el nombre '" + all[i].Nombre + "' (ID #" + all[i].IdProv + ").");
                        }
                    }

                    using (OleDbCommand upd = new OleDbCommand(
                        "UPDATE [Proveedores] SET [nom_prov] = ?, [dir_prov] = ?, [fono_prov] = ?, [fax_prov] = ?, [mail_prov] = ? WHERE [id_prov] = ? AND [nom_prov] = ?",
                        conn, tx))
                    {
                        AddTextParam(upd, "@nom", nombre, MaxNombre);
                        AddTextParam(upd, "@dir", direccion, MaxDireccion);
                        AddTextParam(upd, "@fon", telefono, MaxTelefono);
                        AddTextParam(upd, "@fax", fax, MaxFax);
                        AddTextParam(upd, "@mail", correo, MaxCorreo);
                        AddIntParam(upd, "@id", idProv);
                        AddTextParam(upd, "@orig", target.RawNombre, MaxNombre);
                        int affected = upd.ExecuteNonQuery();
                        if (affected == 0)
                        {
                            throw new WorkerException("Concurrency", "No se pudo actualizar el proveedor en Access porque cambió concurrentemente.");
                        }
                    }

                    int otCount = ExecuteScalarInt(conn, tx, "SELECT COUNT(*) FROM [OT_PROV] WHERE [id_prov] = ?", idProv);
                    tx.Commit();

                    return new ProviderRow
                    {
                        IdProv = idProv,
                        RawNombre = nombre,
                        Nombre = nombre,
                        Direccion = direccion,
                        Telefono = telefono,
                        Fax = fax,
                        Correo = correo,
                        CantidadOts = otCount
                    };
                }
            });

            Dictionary<string, object> resp = Ok();
            resp["provider"] = ToDto(updated, false);
            return resp;
        }

        private static Dictionary<string, object> HandleDeleteProvider(Dictionary<string, object> req)
        {
            string mdbPath = RequireExistingMdbPath(req);
            int idProv = GetInt(req, "idProv");
            string originalNombre = GetString(req, "originalNombre");
            if (idProv <= 0)
            {
                throw new WorkerException("Argument", "El ID del proveedor a eliminar es inválido.");
            }

            string providerUsed = string.Empty;
            ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                using (OleDbTransaction tx = conn.BeginTransaction())
                {
                    List<ProviderRow> all = LoadProviders(conn, null, tx);
                    ProviderRow target = null;
                    for (int i = 0; i < all.Count; i++)
                    {
                        if (all[i].IdProv == idProv &&
                            (string.IsNullOrEmpty(originalNombre) || string.Equals(all[i].RawNombre, originalNombre, StringComparison.Ordinal)))
                        {
                            target = all[i];
                            break;
                        }
                    }

                    if (target == null)
                    {
                        throw new WorkerException("Concurrency",
                            "El proveedor ID #" + idProv + " ya no se encuentra en la base de datos Access.");
                    }

                    int otCount = ExecuteScalarInt(conn, tx, "SELECT COUNT(*) FROM [OT_PROV] WHERE [id_prov] = ?", idProv);
                    if (otCount > 0)
                    {
                        throw new WorkerException("InvalidOperation",
                            "No es posible eliminar '" + target.Nombre + "' (ID #" + idProv + ") porque posee " + otCount + " OT(s) asociada(s) en OT_PROV. Reasigne sus OTs antes de eliminar.");
                    }

                    using (OleDbCommand del = new OleDbCommand(
                        "DELETE FROM [Proveedores] WHERE [id_prov] = ? AND [nom_prov] = ?",
                        conn, tx))
                    {
                        AddIntParam(del, "@id", idProv);
                        AddTextParam(del, "@nom", target.RawNombre, MaxNombre);
                        int affected = del.ExecuteNonQuery();
                        if (affected == 0)
                        {
                            throw new WorkerException("Concurrency", "El registro fue modificado concurrentemente y no pudo eliminarse.");
                        }
                    }

                    tx.Commit();
                    return true;
                }
            });

            return Ok();
        }

        private static Dictionary<string, object> HandleReassignWorkOrders(Dictionary<string, object> req)
        {
            string mdbPath = RequireExistingMdbPath(req);
            int sourceId = GetInt(req, "sourceIdProv");
            int targetId = GetInt(req, "targetIdProv");
            if (sourceId <= 0 || targetId <= 0 || sourceId == targetId)
            {
                throw new WorkerException("Argument", "Los IDs origen y destino para reasignación en Access deben ser válidos y distintos.");
            }

            string providerUsed = string.Empty;
            int reassigned = ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                using (OleDbTransaction tx = conn.BeginTransaction())
                {
                    int srcExists = ExecuteScalarInt(conn, tx, "SELECT COUNT(*) FROM [Proveedores] WHERE [id_prov] = ?", sourceId);
                    if (srcExists == 0)
                    {
                        throw new WorkerException("InvalidOperation", "El proveedor origen ID #" + sourceId + " no existe en Access.");
                    }

                    int dstExists = ExecuteScalarInt(conn, tx, "SELECT COUNT(*) FROM [Proveedores] WHERE [id_prov] = ?", targetId);
                    if (dstExists == 0)
                    {
                        throw new WorkerException("InvalidOperation", "El proveedor destino ID #" + targetId + " no existe en Access.");
                    }

                    int affected;
                    using (OleDbCommand upd = new OleDbCommand("UPDATE [OT_PROV] SET [id_prov] = ? WHERE [id_prov] = ?", conn, tx))
                    {
                        AddIntParam(upd, "@dst", targetId);
                        AddIntParam(upd, "@src", sourceId);
                        affected = upd.ExecuteNonQuery();
                    }

                    tx.Commit();
                    return affected;
                }
            });

            Dictionary<string, object> resp = Ok();
            resp["reassignedCount"] = reassigned;
            return resp;
        }

        private static Dictionary<string, object> HandleSanitize(Dictionary<string, object> req)
        {
            string mdbPath = RequireExistingMdbPath(req);
            bool deduplicate = GetBool(req, "deduplicateProviders");
            bool removeZeroOts = GetBool(req, "removeCorruptZeroOtRows");
            bool trimWhitespace = GetBool(req, "trimWhitespace");

            int mergedDuplicates = 0;
            int reassignedOts = 0;
            int removedCorruptOtRows = 0;
            int trimmedProviderRows = 0;
            List<string> actions = new List<string>();
            string providerUsed = string.Empty;

            ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                Dictionary<int, int> otCounts = LoadOtCounts(conn);
                using (OleDbTransaction tx = conn.BeginTransaction())
                {
                    if (deduplicate)
                    {
                        List<ProviderRow> all = LoadProviders(conn, otCounts, tx);
                        Dictionary<string, List<ProviderRow>> groups = new Dictionary<string, List<ProviderRow>>(StringComparer.OrdinalIgnoreCase);
                        for (int i = 0; i < all.Count; i++)
                        {
                            string key = all[i].Nombre.ToUpperInvariant();
                            List<ProviderRow> list;
                            if (!groups.TryGetValue(key, out list))
                            {
                                list = new List<ProviderRow>();
                                groups[key] = list;
                            }
                            list.Add(all[i]);
                        }

                        foreach (KeyValuePair<string, List<ProviderRow>> kv in groups)
                        {
                            if (kv.Value.Count <= 1)
                            {
                                continue;
                            }

                            kv.Value.Sort(delegate(ProviderRow a, ProviderRow b)
                            {
                                int cmpOts = b.CantidadOts.CompareTo(a.CantidadOts);
                                return cmpOts != 0 ? cmpOts : a.IdProv.CompareTo(b.IdProv);
                            });

                            ProviderRow canonical = kv.Value[0];
                            for (int i = 1; i < kv.Value.Count; i++)
                            {
                                ProviderRow dup = kv.Value[i];
                                int moved = 0;
                                using (OleDbCommand upd = new OleDbCommand("UPDATE [OT_PROV] SET [id_prov] = ? WHERE [id_prov] = ?", conn, tx))
                                {
                                    AddIntParam(upd, "@dst", canonical.IdProv);
                                    AddIntParam(upd, "@src", dup.IdProv);
                                    moved = upd.ExecuteNonQuery();
                                }

                                using (OleDbCommand del = new OleDbCommand("DELETE FROM [Proveedores] WHERE [id_prov] = ? AND [nom_prov] = ?", conn, tx))
                                {
                                    AddIntParam(del, "@id", dup.IdProv);
                                    AddTextParam(del, "@nom", dup.RawNombre, MaxNombre);
                                    del.ExecuteNonQuery();
                                }

                                mergedDuplicates++;
                                reassignedOts += moved;
                                actions.Add(string.Format(CultureInfo.InvariantCulture,
                                    "Duplicado '{0}' (ID #{1}, {2} OTs movidas) fusionado en ID #{3}.",
                                    dup.Nombre, dup.IdProv, moved, canonical.IdProv));
                            }
                        }
                    }

                    if (removeZeroOts)
                    {
                        using (OleDbCommand delZero = new OleDbCommand(
                            "DELETE FROM [OT_PROV] WHERE [id_ot] = 0 AND ([id_prov] = 0 OR [id_prov] IS NULL) AND ([n_ot] = 0 OR [n_ot] IS NULL)",
                            conn, tx))
                        {
                            int removed = delZero.ExecuteNonQuery();
                            removedCorruptOtRows += removed;
                            if (removed > 0)
                            {
                                actions.Add(string.Format(CultureInfo.InvariantCulture,
                                    "Eliminada(s) {0} fila(s) corrupta(s) en OT_PROV con id_ot=0, id_prov=0 y n_ot=0.", removed));
                            }
                        }
                    }

                    if (trimWhitespace)
                    {
                        List<ProviderRow> remaining = LoadProviders(conn, null, tx);
                        Dictionary<string, int> remainingNames = CountNormalizedNames(remaining);

                        for (int i = 0; i < remaining.Count; i++)
                        {
                            ProviderRow p = remaining[i];
                            using (OleDbCommand rawCmd = new OleDbCommand(
                                "SELECT [nom_prov], [dir_prov], [fono_prov], [fax_prov], [mail_prov] FROM [Proveedores] WHERE [id_prov] = ? AND [nom_prov] = ?",
                                conn, tx))
                            {
                                AddIntParam(rawCmd, "@id", p.IdProv);
                                AddTextParam(rawCmd, "@nom", p.RawNombre, MaxNombre);
                                using (OleDbDataReader rr = rawCmd.ExecuteReader())
                                {
                                    if (!rr.Read())
                                    {
                                        continue;
                                    }

                                    string rNom = rr.IsDBNull(0) ? string.Empty : Convert.ToString(rr.GetValue(0), CultureInfo.InvariantCulture) ?? string.Empty;
                                    string rDir = rr.IsDBNull(1) ? string.Empty : Convert.ToString(rr.GetValue(1), CultureInfo.InvariantCulture) ?? string.Empty;
                                    string rFon = rr.IsDBNull(2) ? string.Empty : Convert.ToString(rr.GetValue(2), CultureInfo.InvariantCulture) ?? string.Empty;
                                    string rFax = rr.IsDBNull(3) ? string.Empty : Convert.ToString(rr.GetValue(3), CultureInfo.InvariantCulture) ?? string.Empty;
                                    string rMail = rr.IsDBNull(4) ? string.Empty : Convert.ToString(rr.GetValue(4), CultureInfo.InvariantCulture) ?? string.Empty;

                                    string tNom = rNom.Trim();
                                    string tDir = rDir.Trim();
                                    string tFon = rFon.Trim();
                                    string tFax = rFax.Trim();
                                    string tMail = rMail.Trim();

                                    bool canChangeNom = !string.Equals(rNom, tNom, StringComparison.Ordinal) && tNom.Length > 0 && !IsDuplicate(remainingNames, tNom);
                                    string nextNom = canChangeNom ? tNom : rNom;

                                    if (!string.Equals(rNom, nextNom, StringComparison.Ordinal) ||
                                        !string.Equals(rDir, tDir, StringComparison.Ordinal) ||
                                        !string.Equals(rFon, tFon, StringComparison.Ordinal) ||
                                        !string.Equals(rFax, tFax, StringComparison.Ordinal) ||
                                        !string.Equals(rMail, tMail, StringComparison.Ordinal))
                                    {
                                        using (OleDbCommand updTrim = new OleDbCommand(
                                            "UPDATE [Proveedores] SET [nom_prov] = ?, [dir_prov] = ?, [fono_prov] = ?, [fax_prov] = ?, [mail_prov] = ? WHERE [id_prov] = ? AND [nom_prov] = ?",
                                            conn, tx))
                                        {
                                            AddTextParam(updTrim, "@nom", nextNom, MaxNombre);
                                            AddTextParam(updTrim, "@dir", tDir, MaxDireccion);
                                            AddTextParam(updTrim, "@fon", tFon, MaxTelefono);
                                            AddTextParam(updTrim, "@fax", tFax, MaxFax);
                                            AddTextParam(updTrim, "@mail", tMail, MaxCorreo);
                                            AddIntParam(updTrim, "@id", p.IdProv);
                                            AddTextParam(updTrim, "@orig", rNom, MaxNombre);
                                            updTrim.ExecuteNonQuery();
                                            trimmedProviderRows++;
                                        }
                                    }
                                }
                            }
                        }

                        if (trimmedProviderRows > 0)
                        {
                            actions.Add(string.Format(CultureInfo.InvariantCulture,
                                "Espacios sobrantes normalizados en {0} registro(s) de Proveedores.", trimmedProviderRows));
                        }
                    }

                    tx.Commit();
                    return true;
                }
            });

            Dictionary<string, object> resp = Ok();
            resp["mergedDuplicateProviders"] = mergedDuplicates;
            resp["reassignedWorkOrders"] = reassignedOts;
            resp["removedCorruptOtRows"] = removedCorruptOtRows;
            resp["trimmedProviderRows"] = trimmedProviderRows;
            resp["actions"] = actions;
            return resp;
        }

        private static Dictionary<string, object> HandleReadSnapshot(Dictionary<string, object> req)
        {
            Stopwatch sw = Stopwatch.StartNew();
            string mdbPath = RequireExistingMdbPath(req);
            long fileSize = new FileInfo(mdbPath).Length;
            string providerUsed = string.Empty;

            List<Dictionary<string, object>> providers = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> requesters = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> workOrders = new List<Dictionary<string, object>>();
            List<Dictionary<string, object>> details = new List<Dictionary<string, object>>();

            ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                DataTable tablesSchema = conn.GetSchema("Tables");
                HashSet<string> existingTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (DataRow row in tablesSchema.Rows)
                {
                    string tName = Convert.ToString(row["TABLE_NAME"], CultureInfo.InvariantCulture) ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(tName))
                    {
                        existingTables.Add(tName);
                    }
                }

                if (!existingTables.Contains("Proveedores"))
                {
                    throw new WorkerException("InvalidOperation", "El archivo MDB seleccionado no contiene la tabla requerida 'Proveedores'.");
                }

                using (OleDbCommand cmd = new OleDbCommand("SELECT [id_prov], [nom_prov], [dir_prov], [fono_prov], [fax_prov], [mail_prov] FROM [Proveedores]", conn))
                using (OleDbDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string nom = ReadStr(r, 1);
                        if (nom.Length == 0)
                        {
                            continue;
                        }

                        Dictionary<string, object> d = new Dictionary<string, object>();
                        d["legacyIdProv"] = ReadInt(r, 0);
                        d["nombre"] = nom;
                        d["direccion"] = ReadStr(r, 2);
                        d["telefono"] = ReadStr(r, 3);
                        d["fax"] = ReadStr(r, 4);
                        d["correo"] = ReadStr(r, 5);
                        providers.Add(d);
                    }
                }

                if (existingTables.Contains("Solicitante"))
                {
                    using (OleDbCommand cmd = new OleDbCommand("SELECT [id_sol], [nombre_sol], [ape_pat_sol], [ape_mat_sol], [fono_sol], [mail_sol], [alias] FROM [Solicitante]", conn))
                    using (OleDbDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string alias = ReadStr(r, 6);
                            if (alias.Length == 0)
                            {
                                continue;
                            }

                            Dictionary<string, object> d = new Dictionary<string, object>();
                            d["legacyIdSol"] = ReadInt(r, 0);
                            d["nombre"] = ReadStr(r, 1);
                            d["apellidoPaterno"] = ReadStr(r, 2);
                            d["apellidoMaterno"] = ReadStr(r, 3);
                            d["telefono"] = ReadStr(r, 4);
                            d["correo"] = ReadStr(r, 5);
                            d["alias"] = alias;
                            requesters.Add(d);
                        }
                    }
                }

                if (existingTables.Contains("OT_PROV"))
                {
                    using (OleDbCommand cmd = new OleDbCommand(
                        "SELECT [id_ot], [id_prov], [n_ot], [fecha_ot], [activo], [guia_des_ot], [id_n1], [id_n2], [id_n3], [id_n4], [id_n5], [id_n6], [id_n7], [id_n8], [id_n9], [id_n10], [id_nivel], [id_sol] FROM [OT_PROV]",
                        conn))
                    using (OleDbDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int legacyIdOt = ReadInt(r, 0);
                            int numeroOt = ReadInt(r, 2);
                            if (numeroOt <= 0 || legacyIdOt <= 0)
                            {
                                continue;
                            }

                            int legacyIdSol = ReadInt(r, 17);
                            Dictionary<string, object> d = new Dictionary<string, object>();
                            d["legacyIdOt"] = legacyIdOt;
                            d["legacyIdProv"] = ReadInt(r, 1);
                            d["numeroOt"] = numeroOt;
                            d["fechaOt"] = ReadDateIso(r, 3);
                            d["activoFlag"] = ReadBool(r, 4);
                            d["guiaDespacho"] = ReadInt(r, 5);
                            d["idN1"] = ReadInt(r, 6);
                            d["idN2"] = ReadInt(r, 7);
                            d["idN3"] = ReadInt(r, 8);
                            d["idN4"] = ReadInt(r, 9);
                            d["idN5"] = ReadInt(r, 10);
                            d["idN6"] = ReadInt(r, 11);
                            d["idN7"] = ReadInt(r, 12);
                            d["idN8"] = ReadInt(r, 13);
                            d["idN9"] = ReadInt(r, 14);
                            d["idN10"] = ReadInt(r, 15);
                            d["idNivel"] = Math.Max(1, ReadInt(r, 16));
                            d["legacyIdSol"] = legacyIdSol > 0 ? (object)legacyIdSol : null;
                            workOrders.Add(d);
                        }
                    }
                }

                if (existingTables.Contains("Detalle_ot"))
                {
                    using (OleDbCommand cmd = new OleDbCommand("SELECT [Id_Det], [id_ot], [cantidad_det], [detalle_ot], [Estado_det] FROM [Detalle_ot]", conn))
                    using (OleDbDataReader r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            int legacyIdOt = ReadInt(r, 1);
                            string det = ReadStr(r, 3);
                            if (legacyIdOt <= 0 || det.Length == 0)
                            {
                                continue;
                            }

                            Dictionary<string, object> d = new Dictionary<string, object>();
                            d["legacyIdDet"] = ReadInt(r, 0);
                            d["legacyIdOt"] = legacyIdOt;
                            d["cantidad"] = ReadDecimal(r, 2);
                            d["detalle"] = det;
                            d["estadoDet"] = ReadBool(r, 4);
                            details.Add(d);
                        }
                    }
                }

                return true;
            });

            Dictionary<string, object> resp = Ok();
            resp["mdbPath"] = mdbPath;
            resp["fileSizeBytes"] = fileSize;
            resp["oleDbProviderUsed"] = providerUsed;
            resp["queryElapsedMs"] = sw.ElapsedMilliseconds;
            resp["providers"] = providers;
            resp["requesters"] = requesters;
            resp["workOrders"] = workOrders;
            resp["workOrderDetails"] = details;
            return resp;
        }

        private static Dictionary<string, object> HandleCreateTestMdb(Dictionary<string, object> req)
        {
            string mdbPath = GetString(req, "mdbPath").Trim();
            if (mdbPath.Length == 0)
            {
                throw new WorkerException("Argument", "Debe indicar mdbPath.");
            }

            string dir = Path.GetDirectoryName(mdbPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (File.Exists(mdbPath))
            {
                File.Delete(mdbPath);
            }

            bool created = SQLConfigDataSourceW(
                IntPtr.Zero,
                1,
                "Microsoft Access Driver (*.mdb)",
                "CREATE_DB=\"" + mdbPath + "\" General\0");

            if (!created)
            {
                Type adoxType = Type.GetTypeFromProgID("ADOX.Catalog");
                if (adoxType == null)
                {
                    throw new WorkerException("InvalidOperation", "No se pudo crear archivo .mdb vacío mediante ODBC ni ADOX.");
                }

                object cat = Activator.CreateInstance(adoxType);
                try
                {
                    adoxType.InvokeMember(
                        "Create",
                        BindingFlags.InvokeMethod,
                        null,
                        cat,
                        new object[] { "Provider=Microsoft.Jet.OLEDB.4.0;Data Source=" + mdbPath + ";" });
                }
                finally
                {
                    Marshal.FinalReleaseComObject(cat);
                }
            }

            string providerUsed = string.Empty;
            bool seedFixture = GetBool(req, "seedFixture");

            ExecuteWithRetry(mdbPath, ref providerUsed, delegate(OleDbConnection conn)
            {
                using (OleDbCommand c = new OleDbCommand(
                    "CREATE TABLE [Proveedores] ([id_prov] INT, [nom_prov] VARCHAR(50), [dir_prov] VARCHAR(100), [fono_prov] VARCHAR(50), [fax_prov] VARCHAR(50), [mail_prov] VARCHAR(50), CONSTRAINT [PrimaryKey] PRIMARY KEY ([id_prov], [nom_prov]))",
                    conn))
                {
                    c.ExecuteNonQuery();
                }

                using (OleDbCommand c = new OleDbCommand(
                    "CREATE TABLE [Solicitante] ([id_sol] INT PRIMARY KEY, [nombre_sol] VARCHAR(50), [ape_pat_sol] VARCHAR(50), [ape_mat_sol] VARCHAR(50), [fono_sol] VARCHAR(50), [mail_sol] VARCHAR(50), [alias] VARCHAR(50))",
                    conn))
                {
                    c.ExecuteNonQuery();
                }

                using (OleDbCommand c = new OleDbCommand(
                    "CREATE TABLE [OT_PROV] ([id_ot] INT, [id_prov] INT, [n_ot] INT, [fecha_ot] DATETIME, [activo] INT, [guia_des_ot] INT, [id_n1] SMALLINT, [id_n2] SMALLINT, [id_n3] SMALLINT, [id_n4] INT, [id_n5] INT, [id_n6] INT, [id_n7] INT, [id_n8] INT, [id_n9] INT, [id_n10] INT, [id_nivel] INT, [id_sol] INT)",
                    conn))
                {
                    c.ExecuteNonQuery();
                }

                using (OleDbCommand c = new OleDbCommand(
                    "CREATE TABLE [Detalle_ot] ([Id_Det] INT, [id_ot] INT, [cantidad_det] INT, [detalle_ot] MEMO, [Estado_det] BIT)",
                    conn))
                {
                    c.ExecuteNonQuery();
                }

                if (seedFixture)
                {
                    SeedSyntheticFixture(conn);
                }

                return true;
            });

            Dictionary<string, object> resp = Ok();
            resp["mdbPath"] = mdbPath;
            resp["oleDbProviderUsed"] = providerUsed;
            return resp;
        }

        private static void SeedSyntheticFixture(OleDbConnection conn)
        {
            using (OleDbTransaction tx = conn.BeginTransaction())
            {
                InsertFixtureProvider(conn, tx, 1, "ACEROS PLACILLA S.A.", "Av. Brasil 100", "32-210010", "", "contacto@acerosplacilla.cl");
                InsertFixtureProvider(conn, tx, 83, "PROTECVAL INDUSTRIAL", "Limache 420", "32-2841111", "32-2841112", "framirez@protecval.cl, ventas@protecval.cl");
                InsertFixtureProvider(conn, tx, 140, "BATERIAS TUBULAR S.A", "Av. Chena 12624, San Bernardo", "96.893.470-8", "22-9649740", "ventas@tubular.cl");
                InsertFixtureProvider(conn, tx, 191, "BATERIAS TUBULAR S.A", "Av. Chena 12624, Parque Ind.", "96.893.470-8", "229649740", "SURRUTIA@TUBULAR.CL");
                InsertFixtureProvider(conn, tx, 216, "TALLER MECANICO SUR", "Virginia Bravo 777", "32-2550000", "", "taller@mecsur.cl");

                using (OleDbCommand scmd = new OleDbCommand(
                    "INSERT INTO [Solicitante] ([id_sol], [nombre_sol], [ape_pat_sol], [ape_mat_sol], [fono_sol], [mail_sol], [alias]) VALUES (?, ?, ?, ?, ?, ?, ?)",
                    conn, tx))
                {
                    AddIntParam(scmd, "@id", 1);
                    AddTextParam(scmd, "@nom", "Luis", 50);
                    AddTextParam(scmd, "@ap", "Reyes", 50);
                    AddTextParam(scmd, "@am", "", 50);
                    AddTextParam(scmd, "@fon", "32-20001", 50);
                    AddTextParam(scmd, "@mail", "lreyes@cambiaso.cl", 50);
                    AddTextParam(scmd, "@al", "L Reyes", 50);
                    scmd.ExecuteNonQuery();
                }

                // Fila corrupta id_ot=0, id_prov=0, n_ot=0 + 15 OTs válidas para ID 140 + 1 OT para ID 1
                InsertFixtureOt(conn, tx, 0, 0, 0, new DateTime(2020, 1, 1), 0, 0, 0);
                for (int k = 1; k <= 15; k++)
                {
                    int otId = 1000 + k;
                    InsertFixtureOt(conn, tx, otId, 140, 14000 + k, new DateTime(2026, 11, k), 1, 500 + k, 1);
                    InsertFixtureDetail(conn, tx, 5000 + k, otId, 2, "Mantención batería tubular #" + k, true);
                }

                InsertFixtureOt(conn, tx, 2001, 1, 15001, new DateTime(2026, 11, 20), 0, 601, 1);
                InsertFixtureDetail(conn, tx, 6001, 2001, 1, "Fabricación eje acero", false);

                tx.Commit();
            }
        }

        private static void InsertFixtureProvider(OleDbConnection conn, OleDbTransaction tx, int id, string nom, string dir, string fon, string fax, string mail)
        {
            using (OleDbCommand cmd = new OleDbCommand(
                "INSERT INTO [Proveedores] ([id_prov], [nom_prov], [dir_prov], [fono_prov], [fax_prov], [mail_prov]) VALUES (?, ?, ?, ?, ?, ?)",
                conn, tx))
            {
                AddIntParam(cmd, "@id", id);
                AddTextParam(cmd, "@nom", nom, MaxNombre);
                AddTextParam(cmd, "@dir", dir, MaxDireccion);
                AddTextParam(cmd, "@fon", fon, MaxTelefono);
                AddTextParam(cmd, "@fax", fax, MaxFax);
                AddTextParam(cmd, "@mail", mail, MaxCorreo);
                cmd.ExecuteNonQuery();
            }
        }

        private static void InsertFixtureOt(OleDbConnection conn, OleDbTransaction tx, int idOt, int idProv, int nOt, DateTime fecha, int activo, int guia, int idSol)
        {
            using (OleDbCommand cmd = new OleDbCommand(
                "INSERT INTO [OT_PROV] ([id_ot], [id_prov], [n_ot], [fecha_ot], [activo], [guia_des_ot], [id_n1], [id_n2], [id_n3], [id_n4], [id_n5], [id_n6], [id_n7], [id_n8], [id_n9], [id_n10], [id_nivel], [id_sol]) VALUES (?, ?, ?, ?, ?, ?, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, ?)",
                conn, tx))
            {
                AddIntParam(cmd, "@p1", idOt);
                AddIntParam(cmd, "@p2", idProv);
                AddIntParam(cmd, "@p3", nOt);
                OleDbParameter pf = new OleDbParameter("@p4", OleDbType.Date);
                pf.Value = fecha;
                cmd.Parameters.Add(pf);
                AddIntParam(cmd, "@p5", activo);
                AddIntParam(cmd, "@p6", guia);
                AddIntParam(cmd, "@p7", idSol);
                cmd.ExecuteNonQuery();
            }
        }

        private static void InsertFixtureDetail(OleDbConnection conn, OleDbTransaction tx, int idDet, int idOt, int qty, string text, bool estado)
        {
            using (OleDbCommand cmd = new OleDbCommand(
                "INSERT INTO [Detalle_ot] ([Id_Det], [id_ot], [cantidad_det], [detalle_ot], [Estado_det]) VALUES (?, ?, ?, ?, ?)",
                conn, tx))
            {
                AddIntParam(cmd, "@p1", idDet);
                AddIntParam(cmd, "@p2", idOt);
                AddIntParam(cmd, "@p3", qty);
                AddTextParam(cmd, "@p4", text, 255);
                OleDbParameter pb = new OleDbParameter("@p5", OleDbType.Boolean);
                pb.Value = estado;
                cmd.Parameters.Add(pb);
                cmd.ExecuteNonQuery();
            }
        }

        private static Dictionary<int, int> LoadOtCounts(OleDbConnection conn)
        {
            Dictionary<int, int> counts = new Dictionary<int, int>();
            using (OleDbCommand cmd = new OleDbCommand("SELECT [id_prov], COUNT(*) FROM [OT_PROV] WHERE [id_prov] > 0 GROUP BY [id_prov]", conn))
            using (OleDbDataReader r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    int idProv = ReadInt(r, 0);
                    int cnt = ReadInt(r, 1);
                    if (idProv > 0)
                    {
                        counts[idProv] = cnt;
                    }
                }
            }
            return counts;
        }

        private static List<ProviderRow> LoadProviders(OleDbConnection conn, Dictionary<int, int> otCounts, OleDbTransaction tx = null)
        {
            List<ProviderRow> list = new List<ProviderRow>();
            using (OleDbCommand cmd = new OleDbCommand(
                "SELECT [id_prov], [nom_prov], [dir_prov], [fono_prov], [fax_prov], [mail_prov] FROM [Proveedores] ORDER BY [nom_prov], [id_prov]",
                conn))
            {
                if (tx != null)
                {
                    cmd.Transaction = tx;
                }

                using (OleDbDataReader r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        int id = ReadInt(r, 0);
                        string rawNom = r.IsDBNull(1) ? string.Empty : (Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? string.Empty);
                        int ots = 0;
                        if (otCounts != null)
                        {
                            otCounts.TryGetValue(id, out ots);
                        }

                        list.Add(new ProviderRow
                        {
                            IdProv = id,
                            RawNombre = rawNom,
                            Nombre = rawNom.Trim(),
                            Direccion = ReadStr(r, 2),
                            Telefono = ReadStr(r, 3),
                            Fax = ReadStr(r, 4),
                            Correo = ReadStr(r, 5),
                            CantidadOts = ots
                        });
                    }
                }
            }
            return list;
        }

        private static Dictionary<string, int> CountNormalizedNames(List<ProviderRow> rows)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < rows.Count; i++)
            {
                string key = rows[i].Nombre.ToUpperInvariant();
                int cur;
                counts[key] = counts.TryGetValue(key, out cur) ? cur + 1 : 1;
            }
            return counts;
        }

        private static bool IsDuplicate(Dictionary<string, int> nameCounts, string nombre)
        {
            int cur;
            return nameCounts.TryGetValue(nombre.Trim().ToUpperInvariant(), out cur) && cur > 1;
        }

        private static bool MatchesFilter(ProviderRow p, string filter)
        {
            return p.IdProv.ToString(CultureInfo.InvariantCulture).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.Nombre.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.Direccion.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.Telefono.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.Fax.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   p.Correo.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static Dictionary<string, object> ToDto(ProviderRow p, bool isDuplicate)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["idProv"] = p.IdProv;
            d["nombre"] = p.Nombre;
            d["originalNombre"] = p.RawNombre;
            d["direccion"] = p.Direccion;
            d["telefono"] = p.Telefono;
            d["fax"] = p.Fax;
            d["correo"] = p.Correo;
            d["cantidadOts"] = p.CantidadOts;
            d["nombreDuplicado"] = isDuplicate;
            return d;
        }

        private static T ExecuteWithRetry<T>(string mdbPath, ref string providerUsed, Func<OleDbConnection, T> action)
        {
            string ext = Path.GetExtension(mdbPath);
            string[] candidates = string.Equals(ext, ".accdb", StringComparison.OrdinalIgnoreCase)
                ? new string[] { "Microsoft.ACE.OLEDB.16.0", "Microsoft.ACE.OLEDB.12.0" }
                : new string[] { "Microsoft.Jet.OLEDB.4.0", "Microsoft.ACE.OLEDB.12.0", "Microsoft.ACE.OLEDB.16.0" };

            Exception lastConnEx = null;
            for (int c = 0; c < candidates.Length; c++)
            {
                string prov = candidates[c];
                OleDbConnectionStringBuilder csb = new OleDbConnectionStringBuilder();
                csb["Provider"] = prov;
                csb["Data Source"] = mdbPath;
                csb["Persist Security Info"] = false;
                csb["OLE DB Services"] = -4;

                for (int attempt = 0; attempt < 4; attempt++)
                {
                    try
                    {
                        using (OleDbConnection conn = new OleDbConnection(csb.ConnectionString))
                        {
                            conn.Open();
                            providerUsed = prov;
                            return action(conn);
                        }
                    }
                    catch (WorkerException)
                    {
                        throw;
                    }
                    catch (OleDbException oex)
                    {
                        if (IsTransientLockError(oex) && attempt < 3)
                        {
                            Thread.Sleep(45 * (attempt + 1));
                            continue;
                        }

                        if (IsProviderNotRegisteredError(oex))
                        {
                            lastConnEx = oex;
                            break;
                        }

                        throw;
                    }
                    catch (InvalidOperationException iex)
                    {
                        lastConnEx = iex;
                        break;
                    }
                }
            }

            string detail = lastConnEx != null ? lastConnEx.Message : "No se encontró controlador OLEDB Access (32 bits).";
            throw new WorkerException("InvalidOperation",
                "No se pudo abrir la base de datos Access '" + mdbPath + "': " + detail);
        }

        private static bool IsTransientLockError(OleDbException ex)
        {
            string msg = ex.Message ?? string.Empty;
            return msg.IndexOf("already in use", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   msg.IndexOf("Could not lock", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   msg.IndexOf("bloqueo", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   msg.IndexOf("en uso", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsProviderNotRegisteredError(OleDbException ex)
        {
            string msg = ex.Message ?? string.Empty;
            return msg.IndexOf("is not registered", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   msg.IndexOf("no está registrado", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   msg.IndexOf("Class not registered", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string TranslateOleDbError(OleDbException ex)
        {
            string msg = ex.Message ?? "Error OLEDB desconocido en Access.";
            if (msg.IndexOf("duplicate values", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.IndexOf("duplicados", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "La operación infringió una restricción de clave primaria o índice único en Access (" + msg + ").";
            }

            if (msg.IndexOf("too small", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.IndexOf("demasiado pequeño", StringComparison.OrdinalIgnoreCase) >= 0 ||
                msg.IndexOf("truncate", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "Uno de los textos excede la longitud máxima permitida en Access (" + msg + ").";
            }

            return "Error al operar la base Access (.mdb): " + msg;
        }

        private static string RequireExistingMdbPath(Dictionary<string, object> req)
        {
            string path = GetString(req, "mdbPath").Trim();
            if (path.Length == 0)
            {
                throw new WorkerException("Argument", "Debe especificar la ruta del archivo Access (.mdb / .accdb).");
            }

            if (!File.Exists(path))
            {
                throw new WorkerException("FileNotFound", "No se encontró el archivo Access especificado: '" + path + "'.");
            }

            return path;
        }

        private static string ValidateAndTrim(string raw, string fieldName, int maxLen, bool required)
        {
            string trimmed = (raw ?? string.Empty).Trim();
            if (required && trimmed.Length == 0)
            {
                throw new WorkerException("Argument", "El campo '" + fieldName + "' es obligatorio.");
            }

            if (trimmed.Length > maxLen)
            {
                throw new WorkerException("Argument",
                    string.Format(CultureInfo.InvariantCulture,
                        "El campo '{0}' supera el máximo de {1} caracteres permitido en Access (actual: {2}).",
                        fieldName, maxLen, trimmed.Length));
            }

            return trimmed;
        }

        private static int ExecuteCount(OleDbConnection conn, string sql)
        {
            using (OleDbCommand cmd = new OleDbCommand(sql, conn))
            {
                object val = cmd.ExecuteScalar();
                return val == null || val == DBNull.Value ? 0 : Convert.ToInt32(val, CultureInfo.InvariantCulture);
            }
        }

        private static int ExecuteScalarInt(OleDbConnection conn, OleDbTransaction tx, string sql, int idParam)
        {
            using (OleDbCommand cmd = new OleDbCommand(sql, conn, tx))
            {
                AddIntParam(cmd, "@p1", idParam);
                object val = cmd.ExecuteScalar();
                return val == null || val == DBNull.Value ? 0 : Convert.ToInt32(val, CultureInfo.InvariantCulture);
            }
        }

        private static void AddIntParam(OleDbCommand cmd, string name, int value)
        {
            OleDbParameter p = new OleDbParameter(name, OleDbType.Integer);
            p.Value = value;
            cmd.Parameters.Add(p);
        }

        private static void AddTextParam(OleDbCommand cmd, string name, string value, int maxLength)
        {
            OleDbParameter p = new OleDbParameter(name, OleDbType.VarWChar, maxLength);
            p.Value = value ?? string.Empty;
            cmd.Parameters.Add(p);
        }

        private static int ReadInt(OleDbDataReader r, int index)
        {
            if (r.IsDBNull(index))
            {
                return 0;
            }
            return Convert.ToInt32(r.GetValue(index), CultureInfo.InvariantCulture);
        }

        private static string ReadStr(OleDbDataReader r, int index)
        {
            if (r.IsDBNull(index))
            {
                return string.Empty;
            }
            return (Convert.ToString(r.GetValue(index), CultureInfo.InvariantCulture) ?? string.Empty).Trim();
        }

        private static string ReadDateIso(OleDbDataReader r, int index)
        {
            if (r.IsDBNull(index))
            {
                return string.Empty;
            }

            object val = r.GetValue(index);
            if (val is DateTime)
            {
                return ((DateTime)val).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            DateTime parsed;
            string s = Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty;
            if (DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
            {
                return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }

            return string.Empty;
        }

        private static bool ReadBool(OleDbDataReader r, int index)
        {
            if (r.IsDBNull(index))
            {
                return false;
            }

            object val = r.GetValue(index);
            if (val is bool)
            {
                return (bool)val;
            }

            string text = (Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty).Trim().ToLowerInvariant();
            return text == "1" || text == "true" || text == "-1" || text == "sí" || text == "si" || text == "yes";
        }

        private static decimal ReadDecimal(OleDbDataReader r, int index)
        {
            if (r.IsDBNull(index))
            {
                return 0m;
            }

            object val = r.GetValue(index);
            if (val is decimal)
            {
                return (decimal)val;
            }

            decimal parsed;
            string s = (Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty).Trim();
            if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }

            if (decimal.TryParse(s, NumberStyles.Any, CultureInfo.GetCultureInfo("es-CL"), out parsed))
            {
                return parsed;
            }

            return 0m;
        }

        private static string GetString(Dictionary<string, object> req, string key)
        {
            object val;
            if (!req.TryGetValue(key, out val) || val == null)
            {
                return string.Empty;
            }
            return Convert.ToString(val, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        private static int GetInt(Dictionary<string, object> req, string key)
        {
            object val;
            if (!req.TryGetValue(key, out val) || val == null)
            {
                return 0;
            }
            return Convert.ToInt32(val, CultureInfo.InvariantCulture);
        }

        private static bool GetBool(Dictionary<string, object> req, string key)
        {
            object val;
            if (!req.TryGetValue(key, out val) || val == null)
            {
                return false;
            }
            return Convert.ToBoolean(val, CultureInfo.InvariantCulture);
        }
    }
}
