import { ChangeDetectionStrategy, Component } from '@angular/core';
import { AppShellComponent } from './shared/app-shell.component';

@Component({
  selector: 'app-root',
  imports: [AppShellComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<app-shell />`,
})
export class App {}
