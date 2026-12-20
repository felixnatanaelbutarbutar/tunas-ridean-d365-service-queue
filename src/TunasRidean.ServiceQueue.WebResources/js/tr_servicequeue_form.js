/**
 * Microsoft Dynamics 365 Model-Driven App Form & Ribbon Script for tr_servicequeue
 * Register as Web Resource: tr_/js/tr_servicequeue_form.js
 */
var TunasRidean = TunasRidean || {};

TunasRidean.ServiceQueueForm = (function () {
  "use strict";

  const CALL_STATUS_WAITING = 100000000;
  const QUEUE_STATUS_CHECKIN = 100000000;
  const QUEUE_STATUS_ONPROGRESS = 100000001;
  const QUEUE_STATUS_FINISH = 100000002;

  function onLoad(executionContext) {
    const formContext = executionContext.getFormContext();
    const statusAttr = formContext.getAttribute("tr_queuestatus");
    const callStatusAttr = formContext.getAttribute("tr_callstatus");
    const plateCtrl = formContext.getControl("tr_platenumber");

    // E4: Lock Plate Number on form once ticket has been called
    if (plateCtrl && statusAttr && callStatusAttr) {
      const canEdit = statusAttr.getValue() === QUEUE_STATUS_CHECKIN &&
                      callStatusAttr.getValue() === CALL_STATUS_WAITING;
      plateCtrl.setDisabled(!canEdit);
    }

    // Highlight New Customer (E1) & Unverified IDMS fallback (E7)
    const isNew = formContext.getAttribute("tr_isnewcustomer")?.getValue();
    const isUnverified = formContext.getAttribute("tr_isunverified")?.getValue();
    if (isNew) {
      formContext.ui.setFormNotification(
        "Customer Baru (E1): Mohon lengkapi Nama, Telepon, dan Data Kendaraan saat penerimaan.",
        "WARNING", "tr_new_customer_notif");
    }
    if (isUnverified) {
      formContext.ui.setFormNotification(
        "IDMS belum terverifikasi saat Check-In (E7). Sinkronisasi otomatis sedang dijadwalkan.",
        "WARNING", "tr_unverified_notif");
    }
  }

  async function commandCallNext(primaryControl, serviceAdvisorId) {
    const req = {
      ServiceAdvisorId: { guid: serviceAdvisorId },
      getMetadata: function () {
        return {
          boundParameter: null,
          parameterTypes: {
            ServiceAdvisorId: { typeName: "Edm.Guid", structuralProperty: 1 }
          },
          operationType: 0,
          operationName: "tr_CallNextQueue"
        };
      }
    };

    try {
      const response = await Xrm.WebApi.online.execute(req);
      const data = await response.json();
      Xrm.Navigation.openAlertDialog({
        title: "Antrian Dipanggil",
        text: `Nomor ${data.QueueNumber} berhasil dipanggil.\nSuara: ${data.SpokenText}`
      });
      primaryControl?.data?.refresh(false);
    } catch (err) {
      Xrm.Navigation.openErrorDialog({ message: err.message || "Gagal memanggil antrian berikutnya." });
    }
  }

  async function commandStartService(formContext) {
    formContext.getAttribute("tr_queuestatus").setValue(QUEUE_STATUS_ONPROGRESS);
    formContext.getAttribute("tr_servicestarttime").setValue(new Date());
    await formContext.data.save();
  }

  async function commandFinishService(formContext) {
    formContext.getAttribute("tr_queuestatus").setValue(QUEUE_STATUS_FINISH);
    formContext.getAttribute("tr_serviceendtime").setValue(new Date());
    await formContext.data.save();
  }

  return {
    onLoad,
    commandCallNext,
    commandStartService,
    commandFinishService
  };
})();
