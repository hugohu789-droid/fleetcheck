import { mount } from '@vue/test-utils'
import { afterEach, describe, expect, it } from 'vitest'

import { resetMedia, setViewport } from '@/shared/testing/matchMedia'

import DataTable, { type DataColumn } from '../DataTable.vue'

interface Row {
  id: string
  plate: string
}
const column = (key: string, title: string): DataColumn<Row> => ({
  key,
  title,
  render: (row) => `${title} ${row.plate}`,
})

describe('DataTable', () => {
  afterEach(resetMedia)

  it('sorts once per click of the sort button, which the keyboard reaches', async () => {
    setViewport(1280)
    const wrapper = mount(DataTable<Row>, {
      attachTo: document.body,
      props: {
        columns: [{ ...column('plate', 'Plate'), sortField: 'plate' }, column('make', 'Make')],
        rows: [{ id: '1', plate: 'ABC123' }],
        rowKey: (row: Row) => row.id,
        total: 1,
        page: 1,
        pageSize: 20,
        sort: 'plate',
      },
    })
    const button = wrapper.find<HTMLButtonElement>('thead [data-test="sort-plate"]')

    // A real button that takes the focus: the browser clicks it on Enter and Space.
    expect(button.element.tagName).toBe('BUTTON')
    button.element.focus()
    expect(document.activeElement).toBe(button.element)
    await button.trigger('click')

    expect(wrapper.emitted('update:sort')).toEqual([['-plate']])
    wrapper.unmount()
  })

  it('shows changed columns on the cards of a phone too', async () => {
    setViewport(360)
    const wrapper = mount(DataTable<Row>, {
      props: {
        columns: [column('plate', 'Plate'), column('make', 'Make')],
        rows: [{ id: '1', plate: 'ABC123' }],
        rowKey: (row: Row) => row.id,
        total: 1,
        page: 1,
        pageSize: 20,
        sort: 'plate',
      },
    })
    expect(wrapper.find('.card-title').text()).toBe('Plate ABC123')

    await wrapper.setProps({ columns: [column('plate', 'Nummer'), column('model', 'Model')] })

    expect(wrapper.find('.card-title').text()).toBe('Nummer ABC123')
    expect(wrapper.findAll('dt').map((dt) => dt.text())).toEqual(['Model'])
  })
})
