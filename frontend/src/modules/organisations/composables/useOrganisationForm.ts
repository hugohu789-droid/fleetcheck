import type { FormRules } from 'naive-ui'
import { reactive } from 'vue'

import { chosen, email, optional, optionalText, requiredText, rule } from '../forms'
import { jurisdictionDefaults, limits, type Address, type Organisation } from '../types'

type Translate = (key: string, values?: Record<string, unknown>) => string

/** The form's fields, as `useForm` names them: the request's paths (the API's error keys). */
export const organisationFormFields = [
  'tradingName',
  'legalName',
  'nzbn',
  'gstNumber',
  'jurisdictionCode',
  'timeZone',
  'currency',
  'internalNotes',
  'maxFileSizeMb',
  'primaryContact.name',
  'primaryContact.email',
  'primaryContact.phone',
  'billingEmail',
  'physicalAddress.line1',
  'physicalAddress.line2',
  'physicalAddress.city',
  'physicalAddress.region',
  'physicalAddress.postcode',
  'physicalAddress.country',
  'postalAddress.line1',
  'postalAddress.line2',
  'postalAddress.city',
  'postalAddress.region',
  'postalAddress.postcode',
  'postalAddress.country',
  'firstAdmin.email',
  'firstAdmin.displayName',
  'rowVersion',
] as const
export type OrganisationFormField = (typeof organisationFormFields)[number]

const emptyAddress = (country: string) => ({
  line1: '',
  line2: '',
  city: '',
  region: '',
  postcode: '',
  country: country as string | null,
})

/**
 * The state and rules of the create and edit organisation form (specs/organisations-and-subscriptions.md,
 * Organisations): what the inputs hold, filling them from an organisation, the request body, and the same
 * rules as the API's OrganisationFieldsValidator (docs/frontend.md, Forms).
 */
export function useOrganisationForm(t: Translate) {
  const form = reactive({
    tradingName: '',
    legalName: '',
    nzbn: '',
    gstNumber: '',
    jurisdictionCode: 'NZ' as string | null,
    timeZone: 'Pacific/Auckland' as string | null,
    currency: 'NZD' as string | null,
    internalNotes: '',
    maxFileSizeMb: 1 as number | null,
    primaryContact: { name: '', email: '', phone: '' },
    billingEmail: '',
    physicalAddress: emptyAddress('NZ'),
    // Unticked: the postal address is the physical one, sent as null.
    separatePostal: false,
    postalAddress: emptyAddress('NZ'),
    firstAdmin: { email: '', displayName: '' },
  })

  const address = (a: Address | null | undefined, country: string) =>
    a
      ? {
          line1: a.line1,
          line2: a.line2 ?? '',
          city: a.city,
          region: a.region ?? '',
          postcode: a.postcode,
          country: a.country as string | null,
        }
      : emptyAddress(country)

  /** Starts from the organisation (editing), or empty in New Zealand (adding). */
  function fill(organisation?: Organisation | null) {
    const country = organisation?.jurisdictionCode === 'AU-NSW' ? 'AU' : 'NZ'
    Object.assign(form, {
      tradingName: organisation?.tradingName ?? '',
      legalName: organisation?.legalName ?? '',
      nzbn: organisation?.nzbn ?? '',
      gstNumber: organisation?.gstNumber ?? '',
      jurisdictionCode: organisation?.jurisdictionCode ?? 'NZ',
      timeZone: organisation?.timeZone ?? 'Pacific/Auckland',
      currency: organisation?.currency ?? 'NZD',
      internalNotes: organisation?.internalNotes ?? '',
      maxFileSizeMb: Number(organisation?.maxFileSizeMb ?? 1),
      primaryContact: {
        name: organisation?.primaryContact?.name ?? '',
        email: organisation?.primaryContact?.email ?? '',
        phone: organisation?.primaryContact?.phone ?? '',
      },
      billingEmail: organisation?.billingEmail ?? '',
      physicalAddress: address(organisation?.physicalAddress, country),
      separatePostal: !!organisation?.postalAddress,
      postalAddress: address(organisation?.postalAddress, country),
      firstAdmin: { email: '', displayName: '' },
    })
  }

  /** A jurisdiction chosen: its time zone, currency and the physical address's country (still changeable). */
  function chooseJurisdiction(code: string | null) {
    form.jurisdictionCode = code
    const defaults = code ? jurisdictionDefaults[code as keyof typeof jurisdictionDefaults] : null
    if (!defaults) return
    form.timeZone = defaults.timeZone
    form.currency = defaults.currency
    form.physicalAddress.country = defaults.country
  }

  const addressBody = (a: ReturnType<typeof emptyAddress>) => ({
    line1: a.line1.trim(),
    line2: optional(a.line2),
    city: a.city.trim(),
    region: optional(a.region),
    postcode: a.postcode.trim(),
    country: a.country,
  })

  /** The editable fields as both requests take them: text trimmed, blank optional text as null. */
  function fields() {
    return {
      tradingName: form.tradingName.trim(),
      legalName: form.legalName.trim(),
      nzbn: optional(form.nzbn),
      gstNumber: optional(form.gstNumber),
      jurisdictionCode: form.jurisdictionCode,
      timeZone: form.timeZone,
      currency: form.currency,
      internalNotes: optional(form.internalNotes),
      primaryContact: {
        name: form.primaryContact.name.trim(),
        email: form.primaryContact.email.trim(),
        phone: optional(form.primaryContact.phone),
      },
      billingEmail: form.billingEmail.trim(),
      physicalAddress: addressBody(form.physicalAddress),
      postalAddress: form.separatePostal ? addressBody(form.postalAddress) : null,
    }
  }

  function firstAdmin() {
    return { email: form.firstAdmin.email.trim(), displayName: form.firstAdmin.displayName.trim() }
  }

  const addressRules = (prefix: string) => ({
    [`${prefix}.line1`]: [requiredText(t, limits.addressLine)],
    [`${prefix}.line2`]: [optionalText(t, limits.addressLine)],
    [`${prefix}.city`]: [requiredText(t, limits.addressLine)],
    [`${prefix}.region`]: [optionalText(t, limits.addressLine)],
    [`${prefix}.postcode`]: [requiredText(t, limits.postcode)],
    [`${prefix}.country`]: [chosen(t)],
  })

  const rules: FormRules = {
    tradingName: [requiredText(t, limits.name)],
    legalName: [requiredText(t, limits.name)],
    nzbn: [
      rule<string>((value) =>
        value.trim() === '' || /^\d{13}$/.test(value.trim()) ? null : t('organisations.write.nzbn'),
      ),
    ],
    gstNumber: [optionalText(t, limits.gstNumber)],
    jurisdictionCode: [chosen(t)],
    timeZone: [chosen(t)],
    currency: [chosen(t)],
    internalNotes: [optionalText(t, limits.internalNotes)],
    maxFileSizeMb: [
      rule<number | null>((value) =>
        value !== null && Number.isInteger(value) && value >= 1 && value <= limits.fileSizeMb
          ? null
          : t('organisations.write.maxFileSizeMb', { max: limits.fileSizeMb }),
      ),
    ],
    'primaryContact.name': [requiredText(t, limits.contactName)],
    'primaryContact.email': [email(t, limits.email)],
    'primaryContact.phone': [optionalText(t, limits.phone)],
    billingEmail: [email(t, limits.email)],
    ...addressRules('physicalAddress'),
    ...addressRules('postalAddress'),
    'firstAdmin.email': [email(t, limits.email)],
    'firstAdmin.displayName': [requiredText(t, limits.name)],
  }

  return { form, fill, fields, firstAdmin, chooseJurisdiction, rules }
}
