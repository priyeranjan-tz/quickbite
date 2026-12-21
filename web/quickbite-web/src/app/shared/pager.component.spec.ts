import { TestBed } from '@angular/core/testing';
import { PagerComponent } from './pager.component';

describe('PagerComponent', () => {
  async function render(page: number, totalPages: number) {
    const fixture = TestBed.createComponent(PagerComponent);
    fixture.componentRef.setInput('page', page);
    fixture.componentRef.setInput('totalPages', totalPages);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const buttons = Array.from(el.querySelectorAll<HTMLButtonElement>('button'));
    return { fixture, el, buttons, emitted: [] as number[] };
  }

  it('renders nothing for a single page', async () => {
    const { el } = await render(1, 1);

    expect(el.querySelector('nav')).toBeNull();
  });

  it('disables Previous on the first page and Next on the last', async () => {
    const first = await render(1, 3);
    expect(first.buttons[0].disabled).toBe(true);
    expect(first.buttons[1].disabled).toBe(false);
    expect(first.el.textContent).toContain('Page 1 of 3');

    const last = await render(3, 3);
    expect(last.buttons[0].disabled).toBe(false);
    expect(last.buttons[1].disabled).toBe(true);
  });

  it('emits the page to go to', async () => {
    const { fixture, buttons } = await render(2, 3);
    const emitted: number[] = [];
    fixture.componentInstance.pageChange.subscribe((p) => emitted.push(p));

    buttons[0].click();
    buttons[1].click();

    expect(emitted).toEqual([1, 3]);
  });
});
