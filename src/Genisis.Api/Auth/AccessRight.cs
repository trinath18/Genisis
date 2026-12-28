using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Genisis.Api.Auth;

/// <summary>Menu access positions in USR.USRAccess (legacy VB6 CheckAccess).</summary>
public static class AccessRight
{
    public const int MembershipRegistration = 1;
    public const int MembershipAdjustment = 2;
    public const int MembershipEnquiry = 3;
    public const int MembershipUploadBordx = 4;
    public const int MembershipTracking = 14;

    /// <summary>Maintenance > Plan uses the same position as Registration in the desktop menu.</summary>
    public const int PlanMaintenance = 1;

    /// <summary>Maintenance > Benefits also checks position 1 in the desktop menu (mnuBenefits_Click).</summary>
    public const int BenefitsMaintenance = 1;

    /// <summary>Maintenance > Entity (mnuAgent_Click) and Maintenance > Accounts (MaintenanceAccounts_Click) check position 1 too.</summary>
    public const int EntityMaintenance = 1;
    public const int AccountsMaintenance = 1;

    /// <summary>Maintenance > Account Transaction (MnuAccountTrans_Click) checks position 1 too.</summary>
    public const int AccountTransaction = 1;

    /// <summary>Maintenance > Member (MaintenanceOthers) has no click handler in the desktop; it is gated like its siblings in the Maintenance menu, position 1 (a decision).</summary>
    public const int MemberMaintenance = 1;

    /// <summary>Maintenance > Company Info (mnuComInfo) has no click handler and is disabled in the desktop; it is gated like its siblings in the Maintenance menu, position 1 (a decision).</summary>
    public const int CompanyInfo = 1;

    /// <summary>Maintenance > Panel Hospital Maintenance (HOSPanelMaintenance) has no click handler in the desktop; it is gated like its siblings in the Maintenance menu, position 1 (a decision).</summary>
    public const int PanelHospitalMaintenance = 1;

    /// <summary>Maintenance > Bill Templates (new: how each hospital's bill is read for Upload Bill) is gated like its siblings in the Maintenance menu, position 1 (a decision).</summary>
    public const int BillTemplates = 1;

    /// <summary>Maintenance > Surgical Schedule (mnuSurgicalOperation) has no click handler and no form in the desktop; rebuilt, it is gated like its siblings in the Maintenance menu, position 1 (a decision).</summary>
    public const int SurgicalSchedule = 1;

    /// <summary>Contribution Billing > Refund Listing (mnuMCORefundListing, CheckAccess(21)).</summary>
    public const int ContributionRefundListing = 21;

    /// <summary>Claim Bordx > Print Bordx (mnuPrintBordx, CheckAccess(17)).</summary>
    public const int ClaimBordxPrint = 17;

    /// <summary>Contribution Billing > MCO Reinstatement (no click handler in the desktop): gated like Generate Invoice, the other screen that makes MCO invoices, position 8 (a decision).</summary>
    public const int ContributionInvoicing = 8;

    /// <summary>Receipt > Receipt Tracking (mnuReceiptTracking) has no click handler in the desktop; it is gated like Finance > Receipt Enquiry, the other screen that reads receipts, position 9 (a decision).</summary>
    public const int ReceiptTracking = 9;

    /// <summary>Receipt > From Member (mnuReceiptMember) has no click handler in the desktop; it is gated like Receipt Tracking and Finance > Receipt Enquiry, position 9 (a decision).</summary>
    public const int ReceiptMember = 9;

    /// <summary>Receipt > Payor (mnuReceiptPayor) has no click handler in the desktop; it is gated like Receipt From Member, position 9 (a decision).</summary>
    public const int ReceiptPayor = 9;

    /// <summary>Maintenance > Suspension: Suspension_Click checks position 27.</summary>
    public const int Suspension = 27;

    /// <summary>Maintenance > Security > Department: the matrix's own Department right (ACS 111), not the desktop's CheckAccess(2), which is Membership > Adjustment.</summary>
    public const int SecurityDepartment = 111;

    /// <summary>Maintenance > Security > Role Management and User Permission: the matrix's User Permission right (ACS 112), not the desktop's CheckAccess(2).</summary>
    public const int SecurityUsers = 112;

    /// <summary>Maintenance > MMA (Procedures/OPCS): the desktop menu item had no handler; the matrix's Maintenance MMA checkbox is 147.</summary>
    public const int MmaEntry = 147;
    /// <summary>Case > Inquiry (frmCaseInquiry) checks position 7 in mdiMain.</summary>
    public const int CaseEnquiry = 7;

    /// <summary>Case > Registration (frmCaseAdmission) checks position 11 in mdiMain.</summary>
    public const int CaseRegistration = 11;

    /// <summary>Guarantee letter requests from the member portal (not in the desktop): gated like Case > Registration, where a request becomes a case (a decision).</summary>
    public const int MemberLetters = 11;

    /// <summary>Hospital claims from the member portal that the member paid (not in the desktop): gated like Case > Registration, where a claim becomes a case (a decision).</summary>
    public const int MemberClaims = 11;

    /// <summary>Case > Adjustment (frmCaseAdjustmentNew) checks position 12 in mdiMain.</summary>
    public const int CaseAdjustment = 12;

    /// <summary>Case > Tracking (FrmCaseTracking) checks position 15 in mdiMain.</summary>
    public const int CaseTracking = 15;

    /// <summary>Case > Inpatient Case Listing (mnuAppCase_Click, FrmWksBordx) checks position 7.</summary>
    public const int CaseListing = 7;

    /// <summary>Case > Claim ASCII (mnuClaimAscii_Click) checks position 18; Case ASCII has no handler and is gated the same way.</summary>
    public const int ClaimAscii = 18;
    public const int CaseAscii = 18;

    // Menu items with no click handler in mdiMain.frm (their forms are never opened by the desktop app): gated like the
    // closest sibling screen. Keep in step with GenisisUI/src/auth/access.ts.
    public const int CaseTransfer = 12;
    public const int CasePayClaim = 12;
    public const int CaseAuditReview = 12;
    public const int CaseNonDisclosure = 12;
    public const int PanelHospitals = 7;
    public const int MmaCpt = 1;

    // Worksheet menu. Registration (22) and Adjustment (23) are the positions the desktop's SearchForm scan codes LOW001 / LOW002
    // checked (the branches are commented out in Medix.bas); Tracking (24) is LOW003; Enquiry (13) is mnuWSEnq_Click.
    // Send to A/C and Send to A/R have no click handler and are hidden in the desktop: gated like Tracking, the closest sibling.
    // Keep in step with GenisisUI/src/auth/access.ts.
    public const int WorksheetRegistration = 22;

    /// <summary>Invoice > Invoice Processing (<c>mniInvoiceProcess_Click</c>: <c>CheckAccess(22)</c>, "Invoice Entry"); the desktop uses the same position as the Worksheet Registration scan code.</summary>
    public const int InvoiceProcessing = 22;

    /// <summary>Invoice > Original Invoice Update (<c>mniOriginalInvUpd</c>) has no click handler in the desktop and is hidden: it edits invoices, so it is gated like Invoice Processing.</summary>
    public const int InvoiceOriginalUpdate = 22;

    /// <summary>Invoice > Invoice Tracking (<c>mnuInvTrack_Click</c>: <c>CheckAccess(27)</c>).</summary>
    public const int InvoiceTracking = 27;

    /// <summary>Invoice > Invoice HOS Accounting (<c>mnuInvHOSAcc</c>) has no click handler in the desktop and is hidden: gated like Invoice Tracking, the other reporting item of the menu.</summary>
    public const int InvoiceHospitalAccounting = 27;

    /// <summary>Invoice > Invoice MBM Accounting (<c>mnuInvMBMAcc</c>) has no click handler in the desktop and is hidden: gated like Invoice Tracking.</summary>
    public const int InvoiceMemberAccounting = 27;
    public const int WorksheetAdjustment = 23;
    public const int WorksheetTracking = 24;
    public const int WorksheetEnquiry = 13;
    public const int WorksheetSendToAccounts = 24;

    /// <summary>
    /// Claim Bordx screens: position 15, the one Claim Bordx > Worksheet > Insert Worksheet checks (mnuGenerateBordx_Click; Print Bordx checks 17). The Bor Delivery, Monitoring, Approval and Storage items
    /// have no click handler in the desktop, so a position is a decision: they are gated like the first item of the menu.
    /// </summary>
    public const int ClaimBordx = 15;
    public const int WorksheetSendToAr = 24;

    // Finance menu (mdiMain.frm): Invoice Receipt, Short Payment Receipt and Reverse Receipt check 9 (Invoice_Click, mnuInvRecAdj_Click,
    // ReceiptReverse_Click); Notification / Suspension and Suspend / Active 12 (mnuRecMCOOthMan_Click, Suspend_Click); Electronic Banking 10
    // (mnuElectronicBank_Click); SUN Posting 13 (mnuInvoicePositve_Click).
    // Receipt Enquiry has no check in the desktop: gated like Invoice Receipt, the closest sibling. Keep in step with GenisisUI/src/auth/access.ts.
    public const int FinanceReceiptEnquiry = 9;
    public const int FinanceInvoiceReceipt = 9;
    public const int FinanceShortPayment = 9;
    public const int FinanceReverseReceipt = 9;
    public const int FinanceReceiptManual = 12;
    public const int FinanceSuspendActive = 12;
    public const int FinanceElectronicBanking = 10;
    public const int FinanceSunPosting = 13;

    /// <summary>Posting > Invoice > Hospital (mnuPostInvHosp) has no click handler in the desktop; it is gated like Finance > SUN Posting (position 13), the same family of forms (a decision).</summary>
    public const int PostingInvoiceHospital = 13;

    /// <summary>Authorize Claims > DCU Tracking > Claim Report (mnuReport1) has no click handler in the desktop; it is gated like Claim Tracking, the other claim report (CheckAccess(16)): a decision.</summary>
    public const int AuthorizeDcuReport = 16;

    /// <summary>Authorize Claims > Claim Tracking > Claim Report 1 to 4: the desktop's ClaimTracking..ClaimTracking4_Click asked CheckAccess(16) (the Jupiter menu items had no handler).</summary>
    public const int AuthorizeClaimTracking = 16;

    /// <summary>Receipt > Others (mnuOthers) has no click handler in the desktop; it is gated like Receipt Tracking and the other Receipt screens, position 9 (a decision).</summary>
    public const int ReceiptOthers = 9;

    /// <summary>Payment > Contra Allocation (ContraAllocation) has no click handler in the desktop; the Payment screens are gated like Finance > Suspend / Active, the one payment screen the desktop checks (position 12): a decision.</summary>
    public const int PaymentContraAllocation = 12;

    /// <summary>Payment > Enquiry > Payment To Hospital and To Member (PaymentToHospital, PaymentToMember) have no click handler in the desktop; like the other Payment screens they are gated at position 12 (a decision).</summary>
    public const int PaymentEnquiry = 12;

    /// <summary>
    /// Payment > To Hospital, To Member (Pay2MBM(Auto), Pay2MBM, Chq. Cancellation), Payor, Others, Payment Tracking and PV Update (Manual): none has a click handler in the desktop and
    /// their forms are not in the source tree; like the other Payment screens they are gated at position 12 (a decision for the business to confirm).
    /// </summary>
    public const int PaymentTracking = 12;

    /// <summary>Payment > To Hospital (see <see cref="PaymentTracking"/>).</summary>
    public const int PaymentToHospital = 12;

    /// <summary>Payment > To Member > Pay2MBM(Auto), Pay2MBM and Chq. Cancellation (see <see cref="PaymentTracking"/>).</summary>
    public const int PaymentToMember = 12;

    /// <summary>Payment > Payor (see <see cref="PaymentTracking"/>).</summary>
    public const int PaymentPayor = 12;

    /// <summary>Payment > Others (see <see cref="PaymentTracking"/>).</summary>
    public const int PaymentOthers = 12;

    /// <summary>Payment > PV Update (Manual) (see <see cref="PaymentTracking"/>).</summary>
    public const int PaymentPvUpdate = 12;

    public static bool Has(string? access, int position) =>
        access is not null && access.Length >= position && access[position - 1] == '1';

    public static bool Has(ClaimsPrincipal user, int position) =>
        Has(user.FindFirst(TokenService.AccessClaim)?.Value, position);
}

/// <summary>Requires one of the given menu positions (several when screens share read-only endpoints).
/// Class and method attributes stack: both must pass.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class RequireAccessAttribute(int position, params int[] alternatives) : Attribute, IAuthorizationFilter
{
    public int Position => position;
    public IReadOnlyList<int> Positions => [position, .. alternatives];

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated != true) return;
        if (!Positions.Any(p => AccessRight.Has(context.HttpContext.User, p)))
            context.Result = new ObjectResult(Genisis.Api.Common.Errors.Problems.Create(context.HttpContext, StatusCodes.Status403Forbidden, "Forbidden", "Access Denied!")) { StatusCode = StatusCodes.Status403Forbidden };
    }
}
