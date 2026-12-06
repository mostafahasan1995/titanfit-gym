namespace Gym.Domain;

// The English default text of the four templates (same sections as the Arabic one).
public static partial class DocumentDefaults
{
    private static IReadOnlyList<DocumentSection> PrivacyEn =>
    [
        S("Introduction", """
            {{gym.legal_name}} ("the gym") protects the privacy of its members and staff. This policy explains what data we keep, why we keep it, who sees it and how we protect it.
            The gym's system runs on the gym's own computers and local network only; the data is not sent to any internet service.
            """),
        S("The data we keep", """
            - Full name, father's and mother's names, date and place of birth and national number, as on the ID card.
            - Phone number.
            - A photo taken at reception to recognise the member.
            - **A fingerprint template, not a picture of the finger:** a code made by the fingerprint reader from which the finger cannot be drawn again, stored encrypted.
            - The entries to the gym: the date and time of each entry and the computer that recorded it.
            - Memberships, payments, the payment method and receipts.
            - For staff also: position, shift, attendance, leave, salaries, bonuses, deductions, penalties and signed contracts.
            """),
        S("Why we keep it", """
            - To manage memberships and renewals and check a membership at the door.
            - To recognise a person at the door by QR code, fingerprint or member number.
            - To issue receipts and keep the gym's financial records.
            - For staff: to plan working hours, pay salaries and apply the company policy.
            - To contact you about your membership or your work.
            **We do not use the data for advertising, and we never sell it or give it to any business.**
            """),
        S("Who sees the data", """
            - Gym staff only, each according to the permissions the management gives his position.
            - Staff salaries and financial matters only by those the management allows.
            - We give data to nobody outside the gym unless a competent official authority asks for it by law.
            """),
        S("How long we keep it", """
            - A member's data is kept while he is a member, and afterwards as far as the financial records and the entry log need it.
            - When deletion is asked for, the record is hidden from lists and searches; what the financial records need stays.
            - Backups are kept for a limited number of days and then deleted automatically.
            """),
        S("How we protect it", """
            - The system works on the gym's local network only.
            - The databases on the reception and cafeteria computers are encrypted, and fingerprint templates are encrypted on the server.
            - Each employee has his own login and set permissions; deletions, restores and permission changes are logged.
            - A backup is made every day and kept in a safe place.
            """),
        S("Your rights", """
            - To see the data we keep about you.
            - To have wrong data corrected.
            - To have your photo or fingerprint template deleted and use another way in (QR code or member number).
            - To have your data deleted when you leave the gym, except what the financial records need.
            """),
        S("Changes to this policy", """
            The gym may change this policy when needed; the new version is announced at reception. The version you accepted is kept with the date you accepted it.
            """),
        S("Contact", """
            For any question or request about your data: {{gym.legal_name}}, address: {{gym.address}}, phone: {{gym.phone}}.
            Responsible person: {{gym.manager}}.
            """),
    ];

    private static IReadOnlyList<DocumentSection> CompanyEn =>
    [
        S("Scope", """
            These rules apply to everyone working at {{gym.legal_name}} and are part of the employment contract. The management tells the staff about any change.
            """),
        S("Working hours and shifts", """
            - The gym is open every day during the hours the management sets.
            - Each employee has a fixed shift and a weekly day off in the work schedule; the management may change a single day and tells the employee beforehand.
            - The monthly working hours are set by the position.
            """),
        S("Punctuality and attendance", """
            - Every employee records his arrival and departure at the attendance kiosk (staff card, ID card or fingerprint), and never for someone else.
            - Arriving after the shift starts or leaving before it ends is recorded and reviewed with the management.
            - Anyone who forgot to record his departure tells the management the same day so it can be corrected.
            """),
        S("Leave and absence", """
            - Each employee has paid annual leave according to his position, asked for beforehand and approved by the management.
            - Sick leave is supported by a medical report or a clear reason.
            - An absence without permission or an accepted excuse costs that day's pay and is handled by the penalties ladder.
            """),
        S("Overtime", """
            Overtime counts only when the management asked for it beforehand or approves it afterwards. Staying after the shift without a request is not paid overtime.
            """),
        S("Penalties ladder", """
            For a violation the management applies one of these steps, according to its nature and repetition; each step is recorded in the employee's file:
            - **First warning.**
            - **Second warning.**
            - **Deduction from the salary** (an amount or days).
            - **Final warning.**
            - **Dismissal.**
            The management decides the right step for each case.
            """),
        S("Dealing with members", """
            - Treat members with respect and courtesy; answer their questions or pass them to the right person.
            - Let nobody in without a valid membership or the management's permission.
            - Keep the gym clean and the members safe; report any injury or broken equipment at once.
            """),
        S("Cash and cafeteria", """
            - Every sale or payment is entered in the system and the customer gets a receipt.
            - The cashier opens and closes his shift in the system and hands over the cash matching the shift report.
            - Any difference in the cash box or the stock is reported at once.
            """),
        S("Confidentiality", """
            Members' and staff data and the gym's financial matters are confidential: they may not be copied, photographed, shared or used outside work. This duty continues after the employment ends.
            """),
        S("Equipment and computers", """
            - The gym's computers and equipment are used for work only and in the right way.
            - Each employee has his own login and gives it to nobody.
            - Any fault or damage is reported as soon as it happens.
            """),
        S("Appearance and conduct", """
            Keep a proper appearance and the work uniform if there is one, do not smoke inside the gym, and cooperate with colleagues and the management.
            """),
        S("Acknowledgement", """
            I, {{staff.name}}, have read and understood these rules and I will follow them.
            """),
    ];

    private static IReadOnlyList<DocumentSection> TermsEn =>
    [
        S("Membership", """
            A person becomes a member of {{gym.name}} once his data is registered and the membership fee is paid. A membership is personal and cannot be passed to someone else.
            """),
        S("Membership dates and renewal", """
            - A membership starts on the day of payment and ends on the date printed on the receipt.
            - A renewal made before the end starts the day after the current membership ends, so no day is lost.
            - After a membership ends, it is renewed before the next entry.
            """),
        S("Prices and payment", """
            - Prices are those on the price list shown at reception on the day of payment.
            - Payment is possible in US dollars or in Syrian pounds at the gym's exchange rate of that day.
            - Every payment gets a receipt.
            """),
        S("Refunds and freezing", """
            - **Fees paid are not refunded** once the membership has started.
            - A membership can be frozen for travel or illness with the management's approval, up to 30 days a year; its end moves by the days frozen.
            (The management sets its refund and freezing policy and edits this clause to match it.)
            """),
        S("Entering the gym", """
            - A member enters with his QR code, fingerprint or member number.
            - The entry code is personal; giving it to someone else is a violation.
            - Every entry is recorded with its date and time.
            """),
        S("Gym rules", """
            - Wear clean sports clothes and shoes, and use a towel on the machines.
            - Put weights and equipment back after use.
            - Follow the trainers' instructions and do not use a machine you do not know how to use.
            - No smoking and no forbidden substances; respect others in words and behaviour.
            """),
        S("Health and liability", """
            - The member declares he is fit for exercise and has told reception or a trainer about any illness or injury.
            - We advise seeing a doctor before starting if there is any health problem.
            - The member bears the results of injuries caused by not following instructions or by misusing the machines; the gym remains responsible for maintaining its equipment.
            """),
        S("Private trainers", """
            - Private training in the gym is allowed only to trainers registered with the management.
            - A private trainer pays his own membership and the private training service fee set by the management.
            - Payment between a private trainer and his clients is their own matter; the gym is not responsible for it.
            """),
        S("Lost items", """
            The gym is not responsible for personal items lost or left behind; please do not bring valuables. Found items are kept at reception for a limited time.
            """),
        S("Photos and data", """
            A photo of the member is taken at registration to recognise him; his data is handled according to the gym's privacy policy.
            """),
        S("Conduct and ending a membership", """
            The management may warn a member, stop his membership or refuse him entry if he offends others, damages equipment or repeatedly breaks these terms.
            """),
        S("Changes to the terms", """
            The management may change these terms; the new version is announced at reception and shown to the member at renewal.
            """),
        S("Acceptance", """
            I, {{member.name}}, member number {{member.number}}, have read these terms and accept them. Date: {{today}}.
            """),
    ];

    private static IReadOnlyList<DocumentSection> ContractEn =>
    [
        S("The parties", """
            - **First party (employer):** {{gym.legal_name}}, address: {{gym.address}}, registration number: {{gym.registration_no}}, represented by {{gym.manager}}.
            - **Second party (employee):** {{staff.name}}, national number: {{staff.national_no}}, phone: {{staff.phone}}.
            The parties agree as follows:
            """),
        S("The work", """
            The second party works for the first party as **{{position.name}}** and does the related tasks the management gives him.
            """),
        S("Duration", """
            This contract lasts {{contract.duration}}, from {{contract.start}} to {{contract.end}}. It can be renewed by both parties with a new contract.
            """),
        S("Probation", """
            Probation: {{probation.duration}}. During the probation either party may end the contract with seven days' notice.
            """),
        S("Pay", """
            - Monthly salary: **{{salary}} {{currency}}**, the position's salary set by the management.
            - Monthly allowance: {{allowance}}.
            - The salary is paid monthly after the payroll is closed, with a payslip.
            - If the management changes the position's salary, the change applies from the month it sets.
            """),
        S("Working time", """
            - Monthly working hours: {{monthly_hours}}.
            - Shift: {{shift}}; weekly day off: {{day_off}}. The management may change the schedule as the work needs, telling the employee beforehand.
            - The employee records his arrival and departure at the attendance kiosk.
            """),
        S("Leave", """
            - Paid annual leave days: {{leave_days}}.
            - Sick leave with a medical report, unpaid leave with the management's approval, according to the company policy.
            """),
        S("Overtime", """
            Overtime counts only when the management asked for it beforehand or approves it afterwards, and is paid at the hourly rate times the position's overtime multiplier.
            """),
        S("Duties and penalties", """
            The employee follows the first party's company policy and staff rules; for a violation the penalties in them apply: warning, second warning, deduction, final warning, dismissal.
            """),
        S("Confidentiality", """
            The employee keeps members' and staff data and the gym's financial information confidential, during the employment and after it.
            """),
        S("Ending the contract", """
            - The contract ends at the end of its duration unless renewed.
            - Either party may end it earlier with thirty days' written notice.
            - The first party may end it for a serious violation or after the penalties ladder is used up.
            - At the end the employee hands back all tools, keys and cards in his care.
            """),
        S("General", """
            This contract is governed by the laws in force in the Syrian Arab Republic, which apply to anything it does not cover. It is made in two copies, one for each party.
            """),
    ];
}
